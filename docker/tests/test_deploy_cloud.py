"""Local tests: no SSH, Docker, or production services are used."""
import hashlib
import importlib.util
import io
import json
from pathlib import Path
import sys
import tarfile
import tempfile
import types
import unittest
from unittest.mock import patch

if sys.platform == 'win32':
    sys.modules.setdefault('fcntl', types.SimpleNamespace())
spec = importlib.util.spec_from_file_location('deploy_cloud', Path(__file__).parents[1] / 'deploy-cloud.py')
deploy = importlib.util.module_from_spec(spec)
spec.loader.exec_module(deploy)


def digest(value):
    return hashlib.sha256(value).hexdigest()


class IncrementalFrontendTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix='frame-web-test-')
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.patch = patch.object(deploy, 'ROOT', self.root)
        self.patch.start()
        self.addCleanup(self.patch.stop)
        self.base = self.root / 'releases' / 'base'
        (self.base / 'web' / 'assets').mkdir(parents=True)
        (self.base / 'committed').touch()
        (self.base / 'index.html').write_bytes(b'old index')
        (self.base / 'web' / 'assets' / 'keep.js').write_bytes(b'keep')
        (self.base / 'web' / 'assets' / 'old.js').write_bytes(b'old')
        (self.base / 'web' / 'frame-release.txt').write_text('base')
        self.release = self.root / 'releases' / 'next'
        self.release.mkdir()

    def package(self, files, changed, base='base'):
        (self.release / 'frontend-files.json').write_text(json.dumps({
            'base_version': base, 'files': {name: digest(value) for name, value in files.items()}}))
        with tarfile.open(self.release / 'web.tar.gz', 'w:gz') as archive:
            for name, value in changed.items():
                member = tarfile.TarInfo('./' + name)
                member.size = len(value)
                archive.addfile(member, io.BytesIO(value))

    def test_changed_added_reused_deleted(self):
        files = {'index.html': b'new index', 'assets/keep.js': b'keep', 'assets/new.js': b'new'}
        self.package(files, {'index.html': files['index.html'], 'assets/new.js': files['assets/new.js']})
        web = deploy.assemble_frontend(self.release)
        self.assertEqual((self.release / 'index.html').read_bytes(), b'new index')
        self.assertEqual((web / 'assets' / 'keep.js').read_bytes(), b'keep')
        self.assertEqual((web / 'assets' / 'new.js').read_bytes(), b'new')
        self.assertFalse((web / 'assets' / 'old.js').exists())

    def test_unchanged_empty_archive(self):
        files = {'index.html': b'old index', 'assets/keep.js': b'keep'}
        self.package(files, {})
        self.assertEqual((deploy.assemble_frontend(self.release) / 'assets' / 'keep.js').read_bytes(), b'keep')
        self.assertEqual((self.release / 'index.html').read_bytes(), b'old index')

    def test_first_full_release(self):
        files = {'index.html': b'first', 'assets/a.js': b'a'}
        self.package(files, files, base=None)
        self.assertEqual((deploy.assemble_frontend(self.release) / 'assets' / 'a.js').read_bytes(), b'a')

    def test_corrupt_base_or_upload_rejected(self):
        for changed, corrupt_base in [({}, True), ({'index.html': b'wrong'}, False)]:
            with self.subTest(corrupt_base=corrupt_base), tempfile.TemporaryDirectory(dir=self.root) as temp:
                self.release = Path(temp)
                self.package({'index.html': b'old index'}, changed)
                if corrupt_base:
                    (self.base / 'index.html').write_bytes(b'corrupt')
                with self.assertRaisesRegex(RuntimeError, '校验失败'):
                    deploy.assemble_frontend(self.release)
                (self.base / 'index.html').write_bytes(b'old index')

    def test_missing_or_uncommitted_base_rejected(self):
        self.package({'index.html': b'old index'}, {})
        (self.base / 'committed').unlink()
        with self.assertRaisesRegex(RuntimeError, '成功发布'):
            deploy.assemble_frontend(self.release)

    def test_missing_reused_file_rejected(self):
        self.package({'index.html': b'old index', 'assets/keep.js': b'keep'}, {})
        (self.base / 'web' / 'assets' / 'keep.js').unlink()
        with self.assertRaisesRegex(RuntimeError, '缺少文件'):
            deploy.assemble_frontend(self.release)

    def test_legacy_full_archive_supported(self):
        files = {'index.html': b'old index', 'assets/keep.js': b'keep'}
        self.package(files, files)
        (self.release / 'frontend-files.json').unlink()
        self.assertEqual((deploy.assemble_frontend(self.release) / 'assets' / 'keep.js').read_bytes(), b'keep')

    def test_reserved_release_marker_rejected(self):
        self.package({'index.html': b'ok', 'frame-release.txt': b'fake'}, {})
        with self.assertRaisesRegex(ValueError, '无效路径'):
            deploy.assemble_frontend(self.release)

    def test_unexpected_path_and_archive_rejected(self):
        self.package({'../outside': b'bad', 'index.html': b'ok'}, {})
        with self.assertRaisesRegex(ValueError, '无效路径'):
            deploy.assemble_frontend(self.release)

    def test_unexpected_and_symlink_members_rejected(self):
        for symlink in (False, True):
            with self.subTest(symlink=symlink), tempfile.TemporaryDirectory(dir=self.root) as temp:
                self.release = Path(temp)
                self.package({'index.html': b'ok'}, {})
                with tarfile.open(self.release / 'web.tar.gz', 'w:gz') as archive:
                    entry = tarfile.TarInfo('index.html' if symlink else 'extra')
                    if symlink:
                        entry.type = tarfile.SYMTYPE
                        entry.linkname = '/etc/passwd'
                    archive.addfile(entry)
                with self.assertRaisesRegex(ValueError, '意外'):
                    deploy.assemble_frontend(self.release)

    def test_frontend_inventory_follows_backend_only_release(self):
        (self.release / 'committed').touch()
        (self.release / 'before').mkdir()
        (self.release / 'before' / 'previous-release').write_text('base')
        (self.root / 'current-release').write_text('next')
        inventory = deploy.frontend_inventory()
        self.assertEqual(inventory['version'], 'base')
        self.assertEqual(inventory['files']['index.html'], digest(b'old index'))
        self.assertNotIn('frame-release.txt', inventory['files'])

    def test_first_deploy_and_broken_history(self):
        self.assertEqual(deploy.frontend_inventory(), {'version': None, 'files': {}})
        (self.root / 'current-release').write_text('missing')
        with self.assertRaisesRegex(RuntimeError, '未提交'):
            deploy.frontend_inventory()


class IncrementalBackendTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix='frame-deploy-test-')
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.patch = patch.object(deploy, 'ROOT', self.root)
        self.patch.start()
        self.addCleanup(self.patch.stop)
        self.base = self.root / 'releases' / 'base' / 'image-context' / 'publish'
        self.base.mkdir(parents=True)
        (self.base.parent.parent / 'committed').touch()
        self.old = {'API.dll': b'old application', 'lib/native.so': b'unchanged native', 'removed.dll': b'deleted dependency'}
        for name, value in self.old.items():
            path = self.base / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(value)
        self.release = self.root / 'releases' / 'next'
        self.release.mkdir()

    def package(self, files, changed, base='base'):
        (self.release / 'backend-files.json').write_text(json.dumps({
            'base_version': base, 'files': {name: digest(value) for name, value in files.items()}}))
        with tarfile.open(self.release / 'backend.tar.gz', 'w:gz') as archive:
            for name, value in changed.items():
                member = tarfile.TarInfo('./' + name)
                member.size = len(value)
                archive.addfile(member, io.BytesIO(value))

    def test_changed_added_reused_and_deleted_files(self):
        files = {'API.dll': b'new application', 'lib/native.so': self.old['lib/native.so'], 'new.dll': b'new dependency'}
        self.package(files, {'API.dll': files['API.dll'], 'new.dll': files['new.dll']})
        output = deploy.assemble_backend(self.release)
        self.assertEqual({p.relative_to(output).as_posix(): p.read_bytes() for p in output.rglob('*') if p.is_file()}, files)
        self.assertEqual((self.base / 'API.dll').read_bytes(), self.old['API.dll'])
        self.assertFalse((output / 'removed.dll').exists())

    def test_unchanged_release_with_empty_archive(self):
        self.package(self.old, {})
        output = deploy.assemble_backend(self.release)
        self.assertEqual((output / 'API.dll').read_bytes(), self.old['API.dll'])

    def test_full_release_needs_no_base(self):
        self.package(self.old, self.old, base=None)
        self.assertTrue((deploy.assemble_backend(self.release) / 'API.dll').is_file())

    def test_corrupt_reused_file_is_rejected(self):
        self.package(self.old, {})
        (self.base / 'API.dll').write_bytes(b'corrupt')
        with self.assertRaisesRegex(RuntimeError, '校验失败'):
            deploy.assemble_backend(self.release)

    def test_corrupt_uploaded_file_is_rejected(self):
        self.package(self.old, {'API.dll': b'wrong digest'})
        with self.assertRaisesRegex(RuntimeError, '校验失败'):
            deploy.assemble_backend(self.release)

    def test_missing_base_file_is_rejected(self):
        self.package(self.old, {})
        (self.base / 'API.dll').unlink()
        with self.assertRaisesRegex(RuntimeError, '缺少文件'):
            deploy.assemble_backend(self.release)

    def test_uncommitted_base_is_rejected(self):
        self.package(self.old, {})
        (self.base.parent.parent / 'committed').unlink()
        with self.assertRaisesRegex(RuntimeError, '成功发布'):
            deploy.assemble_backend(self.release)

    def test_unexpected_archive_member_is_rejected(self):
        self.package(self.old, {'extra.dll': b'not in manifest'})
        with self.assertRaisesRegex(ValueError, '意外'):
            deploy.assemble_backend(self.release)

    def test_path_traversal_is_rejected(self):
        self.package({'../outside': b'bad'}, {})
        with self.assertRaisesRegex(ValueError, '无效路径'):
            deploy.assemble_backend(self.release)
        self.assertFalse((self.release / 'outside').exists())

    def test_symlink_archive_member_is_rejected(self):
        self.package(self.old, {})
        with tarfile.open(self.release / 'backend.tar.gz', 'w:gz') as archive:
            entry = tarfile.TarInfo('API.dll')
            entry.type = tarfile.SYMTYPE
            entry.linkname = '/etc/passwd'
            archive.addfile(entry)
        with self.assertRaisesRegex(ValueError, '非普通文件'):
            deploy.assemble_backend(self.release)

    def test_legacy_full_archive_still_supported(self):
        self.package(self.old, self.old)
        (self.release / 'backend-files.json').unlink()
        self.assertTrue((deploy.assemble_backend(self.release) / 'API.dll').is_file())

    def test_inventory_uses_active_backend_after_frontend_release(self):
        (self.root / 'backend.cloud.json').write_text(json.dumps({'services': {'backend': {'image': 'frame-backend:base'}}}))
        (self.root / 'current-release').write_text('frontend-only')
        inventory = deploy.backend_inventory()
        self.assertEqual(inventory, {'version': 'base', 'files': {name: digest(value) for name, value in self.old.items()}})

    def test_first_deploy_has_empty_inventory(self):
        self.assertEqual(deploy.backend_inventory(), {'version': None, 'files': {}})

    def test_cleaned_base_falls_back_to_full(self):
        (self.root / 'backend.cloud.json').write_text(json.dumps({'services': {'backend': {'image': 'frame-backend:missing'}}}))
        self.assertEqual(deploy.backend_inventory(), {'version': None, 'files': {}})


if __name__ == '__main__':
    unittest.main()
