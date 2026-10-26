"""Server-side activation. Never modifies the infrastructure Compose or its .env."""
import fcntl
import hashlib
import json
import os
from pathlib import Path
import re
import secrets
import subprocess
import sys
import time
import urllib.request

ROOT = Path('/opt/frame')
NETWORK = 'frame_frame-network'


def run(*args, capture=False):
    return subprocess.run(args, check=True, text=True,
                          stdout=subprocess.PIPE if capture else None).stdout


def inspect(name):
    return json.loads(run('docker', 'inspect', name, capture=True))[0]


def write_json(path, value):
    temporary = path.with_suffix('.tmp')
    temporary.write_text(json.dumps(value, ensure_ascii=False), encoding='utf-8')
    temporary.chmod(0o600)
    temporary.replace(path)


def compose(path):
    run('docker', 'compose', '-p', 'frame-app', '-f', str(path), 'config', '--quiet')
    run('docker', 'compose', '-p', 'frame-app', '-f', str(path), 'up', '-d',
        '--no-deps', '--pull', 'never', 'backend')


def ready(backend=True, version=None):
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
    last = None
    for _ in range(60):
        try:
            if backend:
                info = inspect('backend')
                if not info['State']['Running']:
                    raise RuntimeError('Backend is not running')
                ip = info['NetworkSettings']['Networks'][NETWORK]['IPAddress']
                with opener.open(f'http://{ip}:8080/health/ready', timeout=3) as response:
                    if response.status != 200:
                        raise RuntimeError('Backend readiness failed')
                with opener.open('http://127.0.0.1/health/ready', timeout=3) as response:
                    if response.status != 200:
                        raise RuntimeError('Proxy readiness failed')
            with opener.open('http://127.0.0.1/', timeout=3) as response:
                if response.status != 200:
                    raise RuntimeError('Frontend HTTP check failed')
            if version:
                with opener.open('http://127.0.0.1/frame-release.txt', timeout=3) as response:
                    if response.read().decode().strip() != version:
                        raise RuntimeError('Frontend version mismatch')
            return
        except Exception as error:
            last = error
            time.sleep(2)
    raise RuntimeError(f'Health checks timed out: {last}')


def activate_web(release):
    # Keep old hashed resources for already-open browser tabs, switch index last.
    run('docker', 'cp', str(release / 'web') + '/.', 'nginx:/usr/share/nginx/html/')
    run('docker', 'cp', str(release / 'index.html'), 'nginx:/usr/share/nginx/html/.frame-next.html')
    run('docker', 'exec', 'nginx', 'mv', '/usr/share/nginx/html/.frame-next.html', '/usr/share/nginx/html/index.html')


def restore(snapshot):
    if (snapshot / 'backend.json').exists():
        compose(snapshot / 'backend.json')
    elif (snapshot / 'created-backend').exists():
        # Only remove the application container created by this failed release, never volumes.
        run('docker', 'rm', '-f', 'backend')
    run('docker', 'cp', str(snapshot / 'nginx.conf'), 'nginx:/etc/nginx/conf.d/default.conf')
    run('docker', 'exec', 'nginx', 'nginx', '-t')
    run('docker', 'exec', 'nginx', 'nginx', '-s', 'reload')
    run('docker', 'cp', str(snapshot / 'html') + '/.', 'nginx:/usr/share/nginx/html/')


def main():
    action, version = sys.argv[1:]
    if action not in ('all', 'frontend', 'backend', 'rollback') or not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_.-]{0,63}', version):
        raise ValueError('Invalid action/version')
    os.umask(0o077)
    lock = (ROOT / '.deploy.lock').open('w')
    fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
    release = ROOT / 'releases' / version
    snapshot = release / 'before'
    active = ROOT / 'backend.cloud.json'
    if action == 'rollback':
        if not (release / 'committed').exists():
            raise RuntimeError('Only a committed release can be rolled back')
        if (ROOT / 'current-release').read_text().strip() != version:
            raise RuntimeError('Rollback must target the current release')
        restore(snapshot)
        if (snapshot / 'backend.json').exists():
            write_json(active, json.loads((snapshot / 'backend.json').read_text()))
        elif active.exists():
            active.unlink()
        (ROOT / 'current-release').write_text((snapshot / 'previous-release').read_text())
        ready(backend=(snapshot / 'backend.json').exists())
        print('[OK] Rollback completed', flush=True)
        return
    for name, digest in json.loads((release / 'checksums.json').read_text()).items():
        if Path(name).name != name:
            raise RuntimeError('Invalid manifest path')
        # Stream large image archives on the small-memory cloud host.
        with (release / name).open('rb') as source:
            actual = hashlib.file_digest(source, 'sha256').hexdigest()
        if actual != digest:
            raise RuntimeError('Upload checksum mismatch')
    print('[OK] Upload SHA256 verified', flush=True)
    for name in ('postgres', 'redis', 'rabbitmq', 'nginx'):
        info = inspect(name)
        if not info['State']['Running'] or NETWORK not in info['NetworkSettings']['Networks']:
            raise RuntimeError(f'Infrastructure mismatch: {name}')
    if snapshot.exists():
        raise RuntimeError('Version has already been activated')
    snapshot.mkdir()
    previous = (ROOT / 'current-release')
    (snapshot / 'previous-release').write_text(previous.read_text() if previous.exists() else '')
    if active.exists():
        write_json(snapshot / 'backend.json', json.loads(active.read_text()))
    run('docker', 'cp', 'nginx:/etc/nginx/conf.d/default.conf', str(snapshot / 'nginx.conf'))
    run('docker', 'cp', 'nginx:/usr/share/nginx/html', str(snapshot / 'html'))
    candidate = release / 'backend.json'
    if action in ('all', 'backend'):
        existing = run('docker', 'ps', '-a', '--filter', 'name=^/backend$', '--format', '{{.Names}}', capture=True).strip()
        if existing and (inspect('backend')['Config'].get('Labels') or {}).get('com.docker.compose.project') != 'frame-app':
            raise RuntimeError('Unmanaged backend container exists; refusing to replace it')
        if not existing:
            (snapshot / 'created-backend').touch()
        values = run('docker', 'compose', '--env-file', str(ROOT / '.env'), '-f', str(ROOT / 'compose.yaml'), 'config', '--environment', capture=True)
        env = dict(line.split('=', 1) for line in values.splitlines() if '=' in line)
        for key in ('POSTGRES_PASSWORD', 'REDIS_PASSWORD', 'POSTGRES_USER', 'POSTGRES_DB'):
            if not env.get(key):
                raise RuntimeError(f'Missing server variable: {key}')
        data = ROOT / 'app-data'
        data.mkdir(exist_ok=True)
        run('chown', '1654:1654', str(data))
        key_file = ROOT / '.frame-jwt'
        if not key_file.exists():
            key_file.write_text(secrets.token_urlsafe(48))
        key_file.chmod(0o600)
        def quote(value):
            return '"' + value.replace('"', '""') + '"'
        password = env['REDIS_PASSWORD']
        if any(c in password for c in ',\r\n'):
            raise RuntimeError('Redis password contains connection-string delimiters; configure an explicit connection string')
        settings = {
            'ASPNETCORE_ENVIRONMENT': 'Production', 'Urls': 'http://+:8080',
            'Security__UseLocalSecrets': 'false', 'Jwt__SigningKey': key_file.read_text().strip(),
            'ConnectionStrings__Default': f'Host=postgres;Port=5432;Database={quote(env["POSTGRES_DB"])};Username={quote(env["POSTGRES_USER"])};Password={quote(env["POSTGRES_PASSWORD"])};Timeout=15',
            'Infrastructure__Redis__Enabled': 'true',
            'Infrastructure__Redis__ConnectionString': f'redis:6379,password={password},abortConnect=false',
            'Security__KnownProxies__0': inspect('nginx')['NetworkSettings']['Networks'][NETWORK]['IPAddress'],
            'Database__MigrateOnStartup': 'false', 'Swagger__OpenOnStartup': 'false',
            'Registration__PublicWebUrl': 'http://8.134.213.31',
        }
        # Optional server-only overrides, including business credentials; never upload local .env.
        overrides = ROOT / 'app.env'
        service = {'image': f'frame-backend:{version}', 'container_name': 'backend',
                   'restart': 'unless-stopped', 'environment': settings,
                   'volumes': [f'{data}:/data', f'{release}/appsettings.json:/data/appsettings.json:ro'],
                   'networks': ['existing']}
        # Compose interpolates dollar signs even in JSON values. Preserve literal credentials.
        service['environment'] = {key: value.replace('$', '$$') for key, value in settings.items()}
        (release / 'appsettings.json').chmod(0o644)
        if overrides.exists():
            service['env_file'] = [str(overrides)]
        write_json(candidate, {'services': {'backend': service}, 'networks': {'existing': {'external': True, 'name': NETWORK}}})
        run('docker', 'load', '-i', str(release / 'backend.tar'))
        image = json.loads(run('docker', 'image', 'inspect', f'frame-backend:{version}', capture=True))[0]
        if image['Os'] != 'linux' or image['Architecture'] != 'amd64':
            raise RuntimeError('Invalid image platform')
    if action in ('all', 'frontend'):
        web = release / 'web'
        web.mkdir()
        run('tar', '-xzf', str(release / 'web.tar.gz'), '-C', str(web))
        (web / 'index.html').replace(release / 'index.html')
        (web / 'frame-release.txt').write_text(version)
        # Nginx workers run as nginx; release directories are private but copied files must be public.
        for path in web.rglob('*'):
            path.chmod(0o755 if path.is_dir() else 0o644)
        (release / 'index.html').chmod(0o644)
    try:
        if action in ('all', 'backend'):
            compose(candidate)
        run('docker', 'cp', str(release / 'nginx.conf'), 'nginx:/etc/nginx/conf.d/default.conf')
        run('docker', 'exec', 'nginx', 'chmod', '644', '/etc/nginx/conf.d/default.conf')
        run('docker', 'exec', 'nginx', 'nginx', '-t')
        run('docker', 'exec', 'nginx', 'nginx', '-s', 'reload')
        if action in ('all', 'frontend'):
            activate_web(release)
        ready(backend=True, version=version if action in ('all', 'frontend') else None)
        if action in ('all', 'backend'):
            write_json(active, json.loads(candidate.read_text()))
        (release / 'committed').touch()
        previous.write_text(version)
        print('[OK] Docker update and service health checks passed', flush=True)
    except Exception:
        print('Activation failed; restoring application snapshot', file=sys.stderr, flush=True)
        restore(snapshot)
        if (snapshot / 'backend.json').exists():
            write_json(active, json.loads((snapshot / 'backend.json').read_text()))
        elif active.exists():
            active.unlink()
        previous.write_text((snapshot / 'previous-release').read_text())
        raise


if __name__ == '__main__':
    try:
        main()
    except Exception as error:
        print(f'[ERROR] {error}', file=sys.stderr)
        sys.exit(1)
