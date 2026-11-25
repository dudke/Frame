import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

spec = importlib.util.spec_from_file_location('database_sync', Path(__file__).parents[1] / 'database-sync.py')
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)


class FakeSync(module.DatabaseSync):
    def __init__(self, release, source, target):
        payload = {'source': {'database': 'Frame'}, 'target': {'database': 'Frame', 'host': 'target'}, 'tunnel_port': 5432}
        super().__init__(release, 'test-version', payload, lambda _: {'Image': 'image'})
        self.source_names = set(source)
        self.target_names = set(target)
        self.fail_at = None
        self.renames = 0

    def names(self, connection):
        return set(self.source_names if connection is self.source else self.target_names)

    def sql(self, connection, statement):
        if statement.startswith('CREATE DATABASE '):
            self.target_names.add(statement.split('"')[1])
        elif statement.startswith('DROP DATABASE '):
            self.target_names.remove(statement.split('"')[1])
        return ''

    def client(self, *args, **kwargs):
        return b''

    def restore_dump(self, database, dump):
        pass

    def terminate(self, name):
        pass

    def rename(self, old, new):
        self.renames += 1
        if self.renames == self.fail_at:
            raise RuntimeError('injected failure')
        if old not in self.target_names or new in self.target_names:
            raise AssertionError('invalid rename')
        self.target_names.remove(old)
        self.target_names.add(new)


class DatabaseSyncTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.sync = FakeSync(Path(self.temp.name), {'Frame', 'Frame-local'}, {'Frame', 'Frame-cloud', 'other'})

    def test_switch_keeps_backups_and_removes_cloud_only_name(self):
        self.sync.prepare()
        self.sync.switch()
        self.assertTrue({'Frame', 'Frame-local', 'other'} <= self.sync.target_names)
        self.assertNotIn('Frame-cloud', self.sync.target_names)
        self.assertEqual(sum('_b' in name for name in self.sync.target_names), 2)
        self.assertEqual(json.loads(self.sync.journal.read_text())['state'], 'switched')

    def test_partial_switch_rolls_back_all_original_names(self):
        self.sync.prepare()
        self.sync.fail_at = 3
        with self.assertRaises(RuntimeError):
            self.sync.switch()
        self.sync.fail_at = None
        self.sync.rollback()
        self.assertEqual(self.sync.target_names, {'Frame', 'Frame-cloud', 'other'})
        self.assertEqual(json.loads(self.sync.journal.read_text())['state'], 'rolled-back')

    def test_prepare_failure_does_not_delete_new_target(self):
        self.sync.entries = [{'name': 'Frame-new', 'stage': 'stage', 'backup': None}]
        self.sync.target_names.add('Frame-new')
        self.sync.rollback()
        self.assertIn('Frame-new', self.sync.target_names)

    def test_changed_target_database_list_stops_before_switch(self):
        self.sync.prepare()
        self.sync.target_names.add('Frame-concurrent')
        with self.assertRaisesRegex(RuntimeError, '发生变化'):
            self.sync.switch()
        self.sync.rollback()
        self.assertTrue({'Frame', 'Frame-cloud', 'Frame-concurrent'} <= self.sync.target_names)

    def test_cleanup_only_after_commit_and_only_current_backups(self):
        self.sync.prepare()
        self.sync.switch()
        other_backup = 'frame_sync_other_b0'
        self.sync.target_names.add(other_backup)
        with self.assertRaisesRegex(RuntimeError, '尚未提交'):
            self.sync.cleanup_backups()
        self.sync.persist('committed')
        (self.sync.release / 'committed').touch()
        self.assertEqual(self.sync.cleanup_backups(), [])
        self.assertEqual(self.sync.target_names, {'Frame', 'Frame-local', 'other', other_backup})
        self.assertEqual(json.loads(self.sync.journal.read_text())['remaining_backups'], [])

    def test_cleanup_failure_preserves_remaining_and_does_not_rollback(self):
        self.sync.prepare()
        self.sync.switch()
        self.sync.persist('committed')
        (self.sync.release / 'committed').touch()
        original_sql = self.sync.sql
        failed = next(item['backup'] for item in self.sync.entries if item['backup'])
        def failing_sql(connection, statement):
            if statement == 'DROP DATABASE ' + module.quoted(failed) + ';':
                raise RuntimeError('injected failure')
            return original_sql(connection, statement)
        self.sync.sql = failing_sql
        self.assertEqual(self.sync.cleanup_backups(), [failed])
        self.assertIn(failed, self.sync.target_names)
        self.assertTrue({'Frame', 'Frame-local'} <= self.sync.target_names)
        self.assertEqual(json.loads(self.sync.journal.read_text())['remaining_backups'], [failed])

    def test_quoted_identifiers(self):
        self.assertEqual(module.quoted('Frame-"a'), '"Frame-""a"')
        with self.assertRaises(ValueError):
            module.quoted('x' * 64)


if __name__ == '__main__':
    unittest.main()
