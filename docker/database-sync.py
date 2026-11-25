"""Prepare PostgreSQL copies and retain cloud databases for recovery.

All PostgreSQL clients run in the existing postgres image with host networking;
the source is reachable only through the SSH reverse tunnel on loopback.
"""
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile


def quoted(value):
    if not isinstance(value, str) or not value or '\x00' in value or len(value.encode()) > 63:
        raise ValueError('数据库名称无效')
    return '"' + value.replace('"', '""') + '"'


class DatabaseSync:
    def __init__(self, release, version, payload, inspect):
        self.release = release
        self.payload = payload
        self.source = payload['source']
        self.target = dict(payload['target'])
        self.image = inspect('postgres')['Image']
        if self.target['host'] == 'postgres':
            self.target['host'] = inspect('postgres')['NetworkSettings']['Networks']['frame_frame-network']['IPAddress']
        self.source = dict(self.source, host='127.0.0.1', port=int(payload['tunnel_port']))
        if not 1 <= self.source['port'] <= 65535:
            raise ValueError('数据库隧道端口无效')
        if self.source['database'] != self.target['database']:
            raise ValueError('来源和目标主库名必须一致')
        quoted(self.source['database'])
        self.journal = release / 'database-sync.json'
        self.prefix = 'frame_sync_' + hashlib.sha256(version.encode()).hexdigest()[:12]
        self.entries = []
        self.env_paths = []
        self.switching = False

    def close(self):
        for path in self.env_paths:
            path.unlink(missing_ok=True)
        self.env_paths.clear()

    def env_file(self, connection):
        fd, name = tempfile.mkstemp(prefix='.db-env-', dir=self.release, text=True)
        path = Path(name)
        self.env_paths.append(path)
        with os.fdopen(fd, 'w', encoding='utf-8') as stream:
            for key, value in [('PGHOST', connection['host']), ('PGPORT', str(connection['port'])),
                               ('PGUSER', connection['user']), ('PGPASSWORD', connection['password']),
                               ('PGCONNECT_TIMEOUT', '15')]:
                if '\n' in value or '\r' in value or '\x00' in value:
                    raise ValueError('数据库连接包含无效字符')
                stream.write(key + '=' + value + '\n')
        return path

    def client(self, connection, command, args, input=None, output=None):
        env = self.env_file(connection)
        try:
            return subprocess.run(['docker', 'run', '--rm', '--network', 'host', '--env-file', str(env),
                                   '-i', '--entrypoint', command, self.image, *args],
                                  input=input, stdout=output or subprocess.PIPE, stderr=subprocess.PIPE,
                                  check=True).stdout
        except subprocess.CalledProcessError as error:
            # Client errors may include credentials or connection details; do not print them.
            raise RuntimeError(f'{command} 执行失败（退出码 {error.returncode}），同步已停止') from None
        finally:
            env.unlink(missing_ok=True)
            self.env_paths.remove(env)

    def sql(self, connection, statement):
        return self.client(connection, 'psql', ['-X', '-q', '-A', '-t', '-v', 'ON_ERROR_STOP=1', '-d', 'postgres'],
                           input=statement.encode('utf-8')).decode('utf-8').strip()

    def names(self, connection):
        result = self.sql(connection, "SELECT COALESCE(json_agg(datname ORDER BY datname),'[]'::json) FROM pg_database WHERE NOT datistemplate;")
        return set(json.loads(result))

    def persist(self, state, remaining_backups=None):
        temporary = self.journal.with_suffix('.tmp')
        record = {'state': state, 'entries': self.entries}
        if remaining_backups is not None:
            record['remaining_backups'] = remaining_backups
        temporary.write_text(json.dumps(record, ensure_ascii=False), encoding='utf-8')
        temporary.chmod(0o600)
        temporary.replace(self.journal)

    def prepare(self):
        if self.journal.exists():
            raise RuntimeError('此版本已有数据库同步记录，不能重复执行')
        source_names = self.names(self.source)
        target_names = self.names(self.target)
        catalog = self.source['database']
        if catalog not in source_names:
            raise RuntimeError('来源业务主库不存在')
        source_names = {name for name in source_names if name == catalog or name.startswith(catalog + '-')}
        target_names = {name for name in target_names if name == catalog or name.startswith(catalog + '-')}
        for index, name in enumerate(sorted(source_names | target_names)):
            stage = f'{self.prefix}_s{index}'
            backup = f'{self.prefix}_b{index}'
            if stage in self.names(self.target) or backup in self.names(self.target):
                raise RuntimeError('数据库临时名或备份名已存在，已停止同步')
            self.entries.append({'name': name, 'stage': stage if name in source_names else None,
                                 'backup': backup if name in target_names else None})
        self.persist('preparing')
        for item in self.entries:
            if not item['stage']:
                continue
            self.sql(self.target, 'CREATE DATABASE ' + quoted(item['stage']) + ' TEMPLATE template0;')
            with tempfile.TemporaryFile(dir=self.release) as dump:
                self.client(self.source, 'pg_dump', ['-Fc', '--no-owner', '--no-privileges', '-d', item['name']], output=dump)
                dump.seek(0)
                self.restore_dump(item['stage'], dump)
        self.persist('prepared')

    def restore_dump(self, database, dump):
        env = self.env_file(self.target)
        try:
            result = subprocess.run(['docker', 'run', '--rm', '--network', 'host', '--env-file', str(env),
                                     '-i', '--entrypoint', 'pg_restore', self.image, '--exit-on-error',
                                     '--no-owner', '--no-privileges', '-d', database],
                                    stdin=dump, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
            if result.returncode:
                raise RuntimeError(f'pg_restore 执行失败（退出码 {result.returncode}）')
        finally:
            env.unlink(missing_ok=True)
            self.env_paths.remove(env)

    def terminate(self, name):
        literal = "'" + name.replace("'", "''") + "'"
        self.sql(self.target, 'SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = ' + literal + ' AND pid <> pg_backend_pid();')

    def rename(self, old, new):
        self.terminate(old)
        self.sql(self.target, 'ALTER DATABASE ' + quoted(old) + ' RENAME TO ' + quoted(new) + ';')

    def switch(self):
        current = self.names(self.target)
        catalog = self.target['database']
        current = {name for name in current if name == catalog or name.startswith(catalog + '-')}
        expected = {item['name'] for item in self.entries if item['backup']}
        if current != expected:
            raise RuntimeError('准备期间云端数据库列表发生变化，已停止同步')
        self.persist('switching')
        self.switching = True
        for item in self.entries:
            if item['backup']:
                self.rename(item['name'], item['backup'])
            if item['stage']:
                self.rename(item['stage'], item['name'])
        self.persist('switched')

    def rollback(self):
        if not self.entries:
            return
        names = self.names(self.target)
        for item in reversed(self.entries):
            name, stage, backup = item['name'], item['stage'], item['backup']
            if backup and backup in names:
                if name in names:
                    self.terminate(name)
                    self.sql(self.target, 'DROP DATABASE ' + quoted(name) + ';')
                    names.remove(name)
                self.rename(backup, name)
                names.remove(backup)
                names.add(name)
            elif self.switching and not backup and stage and stage not in names and name in names:
                self.terminate(name)
                self.sql(self.target, 'DROP DATABASE ' + quoted(name) + ';')
                names.remove(name)
            if stage and stage in names:
                self.terminate(stage)
                self.sql(self.target, 'DROP DATABASE ' + quoted(stage) + ';')
                names.remove(stage)
        self.persist('rolled-back')

    def cleanup_backups(self):
        if not (self.release / 'committed').is_file() or json.loads(self.journal.read_text(encoding='utf-8')).get('state') != 'committed':
            raise RuntimeError('发布尚未提交，不能删除数据库备份')
        backups = [item['backup'] for item in self.entries if item['backup']]
        if len(set(backups)) != len(backups) or any(not re.fullmatch(re.escape(self.prefix) + r'_b[0-9]+', name) for name in backups):
            raise RuntimeError('数据库备份清单无效，已停止清理')
        names = self.names(self.target)
        remaining = []
        for name in backups:
            if name not in names:
                continue
            try:
                self.terminate(name)
                self.sql(self.target, 'DROP DATABASE ' + quoted(name) + ';')
            except Exception:
                remaining.append(name)
        self.persist('committed', remaining_backups=remaining)
        return remaining
