"""Server-side activation. Never modifies the infrastructure Compose or its .env."""
import fcntl
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import subprocess
import sys
import tarfile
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


def find_runtime(requirements=()):
    """Inspect cached images only; never pull or start the application's entrypoint."""
    for name in ('mcr.microsoft.com/dotnet/aspnet:10.0', 'frame-backend:local'):
        result = subprocess.run(['docker', 'image', 'inspect', name], text=True,
                                stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        if result.returncode:
            continue
        info = json.loads(result.stdout)[0]
        if info['Os'] != 'linux' or info['Architecture'] != 'amd64':
            continue
        probe = subprocess.run(['docker', 'run', '--rm', '--pull', 'never', '--network', 'none',
                                '--entrypoint', 'dotnet', info['Id'], '--list-runtimes'], text=True,
                               stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        if probe.returncode:
            continue
        installed = {}
        for framework, version in re.findall(r'^(Microsoft\.(?:AspNetCore|NETCore)\.App) (\d+\.\d+\.\d+)', probe.stdout, re.M):
            installed.setdefault(framework, []).append(tuple(map(int, version.split('.'))))
        if not all(any(v[0] == 10 for v in installed.get(framework, []))
                   for framework in ('Microsoft.AspNetCore.App', 'Microsoft.NETCore.App')):
            continue
        if any(not any(v[:2] == required[:2] and v >= required for v in installed.get(framework, []))
               for framework, required in requirements):
            continue
        print(f'[完成] 已找到缓存运行时： {name}\n{probe.stdout.strip()}', flush=True)
        return info['Id']
    raise RuntimeError('没有兼容的 linux/amd64 ASP.NET Core 10 缓存运行时。'
                       '请用 docker image ls 和镜像内的 dotnet --list-runtimes 检查。未下载任何镜像。')


def file_digest(path):
    with path.open('rb') as source:
        return hashlib.file_digest(source, 'sha256').hexdigest()


def backend_source(version):
    if not isinstance(version, str) or not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_.-]{0,63}', version):
        raise ValueError('增量基准版本无效')
    release = ROOT / 'releases' / version
    if not (release / 'committed').is_file():
        raise RuntimeError('增量基准不是成功发布的版本')
    source = release / 'image-context' / 'publish'
    if not source.is_dir():
        raise RuntimeError('增量基准发布文件已不存在，请使用全量发布')
    return source


def backend_inventory():
    """Report the active backend, which may differ from the latest frontend release."""
    active = ROOT / 'backend.cloud.json'
    if not active.is_file():
        return {'version': None, 'files': {}}
    image = json.loads(active.read_text())['services']['backend']['image']
    if not image.startswith('frame-backend:'):
        return {'version': None, 'files': {}}
    version = image.removeprefix('frame-backend:')
    try:
        source = backend_source(version)
    except (ValueError, RuntimeError):
        return {'version': None, 'files': {}}
    files = {path.relative_to(source).as_posix(): file_digest(path)
             for path in source.rglob('*') if path.is_file() and not path.is_symlink()}
    return {'version': version, 'files': files}


def frontend_source(version):
    if not isinstance(version, str) or not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_.-]{0,63}', version):
        raise ValueError('前端增量基准版本无效')
    release = ROOT / 'releases' / version
    if not (release / 'committed').is_file():
        raise RuntimeError('前端增量基准不是成功发布的版本')
    if not (release / 'web').is_dir() or not (release / 'index.html').is_file():
        raise RuntimeError('前端增量基准文件已不存在，请重新全量发布')
    return release


def frontend_inventory():
    """Follow committed history: the latest release may contain only a backend."""
    current = ROOT / 'current-release'
    version = current.read_text().strip() if current.is_file() else ''
    visited = set()
    while version:
        if version in visited or not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_.-]{0,63}', version):
            raise RuntimeError('发布历史无效，无法确定前端增量基准')
        visited.add(version)
        release = ROOT / 'releases' / version
        if not (release / 'committed').is_file():
            raise RuntimeError('发布历史包含未提交的版本')
        if (release / 'web').is_dir() and (release / 'index.html').is_file():
            source = frontend_source(version)
            files = {'index.html': file_digest(source / 'index.html')}
            for path in (source / 'web').rglob('*'):
                if path.is_file() and not path.is_symlink():
                    name = path.relative_to(source / 'web').as_posix()
                    if name != 'frame-release.txt':
                        files[name] = file_digest(path)
            return {'version': version, 'files': files}
        previous = release / 'before' / 'previous-release'
        version = previous.read_text().strip() if previous.is_file() else ''
    return {'version': None, 'files': {}}


def assemble_frontend(release):
    """Rebuild and verify every frontend file before switching the active page."""
    web = release / 'web'
    web.mkdir()
    manifest_path = release / 'frontend-files.json'
    manifest = json.loads(manifest_path.read_text(encoding='utf-8')) if manifest_path.is_file() else None
    with tarfile.open(release / 'web.tar.gz', 'r:gz') as archive:
        if manifest:
            expected = manifest.get('files')
            if not isinstance(expected, dict) or 'index.html' not in expected:
                raise ValueError('前端文件清单无效')
            for name, digest in expected.items():
                if (not isinstance(name, str) or not name or name.startswith('/') or name == 'frame-release.txt' or
                        '\\' in name or any(part in ('', '.', '..') for part in name.split('/')) or
                        not isinstance(digest, str) or not re.fullmatch('[a-f0-9]{64}', digest)):
                    raise ValueError('前端文件清单包含无效路径或摘要')
            seen = set()
            for entry in archive.getmembers():
                name = entry.name.removeprefix('./')
                if not entry.isfile() or name not in expected or name in seen:
                    raise ValueError('前端增量包包含意外、重复或非普通文件')
                seen.add(name)
        archive.extractall(web, filter='data')
    if manifest:
        source = frontend_source(manifest['base_version']) if manifest.get('base_version') else None
        reused = 0
        for name, digest in expected.items():
            target = web / name
            if not target.exists():
                original = (source / 'index.html' if name == 'index.html' else source / 'web' / name) if source else None
                if original is None or not original.is_file() or any(part.is_symlink() for part in [original, *original.parents] if part != ROOT.parent):
                    raise RuntimeError(f'前端增量基准缺少文件： {name}，请重新全量发布')
                target.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(original, target)
                reused += 1
            if file_digest(target) != digest:
                raise RuntimeError(f'前端文件校验失败： {name}')
        print(f'[完成] 已组装完整前端：上传 {len(expected) - reused} 个文件，复用 {reused} 个文件', flush=True)
    if not (web / 'index.html').is_file():
        raise RuntimeError('前端发布包缺少首页')
    (web / 'index.html').replace(release / 'index.html')
    return web


def assemble_backend(release):
    """Materialize a complete immutable release from changed files and a verified base."""
    publish = release / 'publish'
    publish.mkdir()
    manifest_path = release / 'backend-files.json'
    # Retain support for older, complete release packages.
    manifest = json.loads(manifest_path.read_text()) if manifest_path.is_file() else None
    with tarfile.open(release / 'backend.tar.gz', 'r:gz') as archive:
        if manifest:
            expected = manifest['files']
            if not isinstance(expected, dict) or not expected:
                raise ValueError('后端文件清单无效')
            for name, digest in expected.items():
                if (not isinstance(name, str) or not name or name.startswith('/') or
                        '\\' in name or any(part in ('', '.', '..') for part in name.split('/')) or
                        not isinstance(digest, str) or not re.fullmatch('[a-f0-9]{64}', digest)):
                    raise ValueError('后端文件清单包含无效路径或摘要')
            seen = set()
            for entry in archive.getmembers():
                name = entry.name.removeprefix('./')
                if entry.isdir() and name in ('', '.'):
                    continue
                if not entry.isfile() or name not in expected or name in seen:
                    raise ValueError('增量包包含意外、重复或非普通文件')
                seen.add(name)
        archive.extractall(publish, filter='data')
    if manifest:
        source = backend_source(manifest['base_version']) if manifest.get('base_version') else None
        reused = 0
        for name, digest in manifest['files'].items():
            target = publish / name
            if not target.exists():
                original = source / name if source else None
                if original is None or not original.is_file() or original.is_symlink():
                    raise RuntimeError(f'增量基准缺少文件： {name}，请重新全量发布')
                target.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(original, target)
                reused += 1
            if file_digest(target) != digest:
                raise RuntimeError(f'后端文件校验失败： {name}')
        print(f'[完成] 已组装完整后端：上传 {len(manifest["files"]) - reused} 个文件，复用 {reused} 个文件', flush=True)
    return publish


def build_backend(release, version):
    phase = time.monotonic()
    publish = assemble_backend(release)
    print(f'[耗时] 后端产物组装和校验：{time.monotonic() - phase:.1f} 秒', flush=True)
    for name in ('API.dll', 'API.deps.json', 'API.runtimeconfig.json', 'API.xml', 'libSkiaSharp.so'):
        if not (publish / name).is_file():
            raise RuntimeError(f'缺少 Linux 发布文件： {name}')
    if list(publish.glob('appsettings*.json')):
        raise RuntimeError('应用镜像中不能包含源码配置文件')
    runtime_config = json.loads((publish / 'API.runtimeconfig.json').read_text())['runtimeOptions']
    requirements = [(entry['name'], tuple(map(int, entry['version'].split('.'))))
                    for entry in runtime_config['frameworks']]
    phase = time.monotonic()
    runtime = find_runtime(requirements)
    print(f'[耗时] 运行时检查：{time.monotonic() - phase:.1f} 秒', flush=True)
    runtime_tag = 'frame-runtime:' + runtime.removeprefix('sha256:')[:16]
    run('docker', 'tag', runtime, runtime_tag)
    for path in publish.rglob('*'):
        path.chmod(0o755 if path.is_dir() else 0o644)
    publish.chmod(0o755)
    context = release / 'image-context'
    context.mkdir()
    publish.replace(context / 'publish')
    (context / 'Dockerfile').write_bytes((release / 'Dockerfile').read_bytes())
    phase = time.monotonic()
    run('docker', 'build', '--pull=false', '--network=none', '--target', 'cloud-runtime',
        '--build-arg', f'FRAME_RUNTIME_IMAGE={runtime_tag}', '-t', f'frame-backend:{version}', str(context))
    image = json.loads(run('docker', 'image', 'inspect', f'frame-backend:{version}', capture=True))[0]
    if image['Os'] != 'linux' or image['Architecture'] != 'amd64':
        raise RuntimeError('镜像平台不符合要求')
    run('docker', 'run', '--rm', '--pull', 'never', '--network', 'none', '--entrypoint', 'dotnet',
        f'frame-backend:{version}', '--list-runtimes')
    print(f'[耗时] 镜像构建和验证：{time.monotonic() - phase:.1f} 秒', flush=True)
    print('[完成] 已使用缓存运行时打包应用镜像，无需下载镜像或编译源码', flush=True)


def compose(path):
    run('docker', 'compose', '-p', 'frame-app', '-f', str(path), 'config', '--quiet')
    run('docker', 'compose', '-p', 'frame-app', '-f', str(path), 'up', '-d',
        '--no-deps', '--pull', 'never', 'backend')


def deployment_catalog(release):
    name = json.loads((release / 'backend-target.json').read_text())['database']
    if not isinstance(name, str) or not name.strip() or len(name.encode('utf-8')) > 63:
        raise RuntimeError('业务主库名称无效')
    if name.casefold() in ('postgres', 'template0', 'template1'):
        raise RuntimeError('业务主库不能使用 PostgreSQL 系统库或维护库')
    return name


def ready(backend=True, version=None):
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
    last = None
    for _ in range(60):
        try:
            if backend:
                info = inspect('backend')
                state = info['State']
                if state.get('Restarting') or not state['Running']:
                    raise RuntimeError(f"后端容器状态：{state['Status']}，退出码：{state['ExitCode']}，重启次数：{info['RestartCount']}")
                network = info['NetworkSettings']['Networks'].get(NETWORK) or {}
                ip = network.get('IPAddress')
                if not ip:
                    raise RuntimeError('后端容器尚未获得 Docker 网络 IPv4 地址')
                with opener.open(f'http://{ip}:8080/health/ready', timeout=3) as response:
                    if response.status != 200:
                        raise RuntimeError('后端就绪检查失败')
                with opener.open('http://127.0.0.1/health/ready', timeout=3) as response:
                    if response.status != 200:
                        raise RuntimeError('代理入口就绪检查失败')
            with opener.open('http://127.0.0.1/', timeout=3) as response:
                if response.status != 200:
                    raise RuntimeError('前端 HTTP 检查失败')
            if version:
                with opener.open('http://127.0.0.1/frame-release.txt', timeout=3) as response:
                    if response.read().decode().strip() != version:
                        raise RuntimeError('前端版本不匹配')
            return
        except Exception as error:
            last = error
            time.sleep(2)
    raise RuntimeError(f'健康检查超时： {last}')


def save_backend_logs(release):
    path = release / 'backend-startup.log'
    try:
        with path.open('w', encoding='utf-8') as output:
            subprocess.run(['docker', 'logs', '--tail', '200', 'backend'],
                           stdout=output, stderr=subprocess.STDOUT, timeout=10, check=True)
        print(f'[提示] 后端启动日志已保存在服务器：{path}', file=sys.stderr, flush=True)
    except (OSError, subprocess.SubprocessError) as error:
        print(f'[警告] 无法保存后端启动日志：{error}', file=sys.stderr, flush=True)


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


def check_database_sync():
    """Called with the deployment lock held."""
    for journal in (ROOT / 'releases').glob('*/database-sync.json'):
        record = json.loads(journal.read_text(encoding='utf-8'))
        state = record.get('state')
        if state in ('committed', 'rolled-back'):
            continue
        # The preparing state is persisted before creating staging databases.
        # Only switching can rename live databases. Keep staging copies for inspection.
        release = journal.parent
        if state == 'preparing' and not (release / 'committed').exists():
            active = ROOT / 'backend.cloud.json'
            if not active.exists() or inspect('backend')['State']['Running']:
                record['state'] = 'rolled-back'
                record['recovery'] = 'abandoned-before-switch; staging databases retained'
                write_json(journal, record)
                print('[提示] 已解除切库前中断的同步记录，保留临时库：' + release.name, flush=True)
                continue
        raise RuntimeError(f'数据库同步需要人工恢复（状态：{state}）：{journal}')


def main():
    if sys.argv[1:] == ['backend-inventory']:
        print(json.dumps(backend_inventory()))
        return
    if sys.argv[1:] == ['frontend-inventory']:
        print(json.dumps(frontend_inventory()))
        return
    if sys.argv[1:] in (['preflight'], ['preflight-frontend']):
        os.umask(0o077)
        with (ROOT / '.deploy.lock').open('a') as lock:
            fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
            check_database_sync()
        if sys.argv[1:] == ['preflight']:
            find_runtime()
        return
    arguments = sys.argv[1:]
    sync_requested = len(arguments) == 3 and arguments[2] == 'sync-database'
    if len(arguments) != (3 if sync_requested else 2):
        raise ValueError('发布参数无效')
    action, version = arguments[:2]
    if sync_requested and action not in ('all', 'backend'):
        raise ValueError('数据库同步只能用于后端发布')
    sync_payload = json.load(sys.stdin) if sync_requested else None
    if action not in ('all', 'frontend', 'backend', 'rollback') or not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_.-]{0,63}', version):
        raise ValueError('发布操作或版本号无效')
    os.umask(0o077)
    lock = (ROOT / '.deploy.lock').open('w')
    fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
    check_database_sync()
    release = ROOT / 'releases' / version
    snapshot = release / 'before'
    active = ROOT / 'backend.cloud.json'
    if action == 'rollback':
        if not (release / 'committed').exists():
            raise RuntimeError('只能回滚已成功提交的发布版本')
        if (ROOT / 'current-release').read_text().strip() != version:
            raise RuntimeError('回滚操作必须针对当前发布版本')
        restore(snapshot)
        if (snapshot / 'backend.json').exists():
            write_json(active, json.loads((snapshot / 'backend.json').read_text()))
        elif active.exists():
            active.unlink()
        (ROOT / 'current-release').write_text((snapshot / 'previous-release').read_text())
        ready(backend=(snapshot / 'backend.json').exists())
        print('[完成] 回滚成功', flush=True)
        return
    phase = time.monotonic()
    for name, digest in json.loads((release / 'checksums.json').read_text()).items():
        if Path(name).name != name:
            raise RuntimeError('校验清单路径无效')
        # Stream large image archives on the small-memory cloud host.
        with (release / name).open('rb') as source:
            actual = hashlib.file_digest(source, 'sha256').hexdigest()
        if actual != digest:
            raise RuntimeError('上传文件校验值不匹配')
    print('[完成] 上传文件 SHA256 校验通过', flush=True)
    print(f'[耗时] 上传文件校验：{time.monotonic() - phase:.1f} 秒', flush=True)
    phase = time.monotonic()
    for name in ('postgres', 'redis', 'rabbitmq', 'nginx'):
        info = inspect(name)
        if not info['State']['Running'] or NETWORK not in info['NetworkSettings']['Networks']:
            raise RuntimeError(f'基础服务配置不匹配： {name}')
    if action in ('all', 'backend'):
        build_backend(release, version)
    print(f'[耗时] 基础服务检查及镜像准备：{time.monotonic() - phase:.1f} 秒', flush=True)
    phase = time.monotonic()
    if snapshot.exists():
        raise RuntimeError('此版本已启用')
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
            raise RuntimeError('存在不受本发布脚本管理的后端容器，已停止替换')
        if not existing:
            (snapshot / 'created-backend').touch()
        appsettings = release / 'appsettings.json'
        source_settings = json.loads(appsettings.read_text(encoding='utf-8'))
        deployment_catalog(release)
        data = ROOT / 'app-data'
        data.mkdir(exist_ok=True)
        run('chown', '1654:1654', str(data))
        key_file = ROOT / '.frame-jwt'
        if not key_file.exists():
            key_file.write_text(secrets.token_urlsafe(48))
        key_file.chmod(0o600)
        settings = {
            'ASPNETCORE_ENVIRONMENT': 'Production', 'Urls': 'http://+:8080',
            'Security__UseLocalSecrets': 'false', 'Jwt__SigningKey': key_file.read_text().strip(),
            # 与发布的 appsettings 保持一致，也防止旧 app.env 覆盖连接选择。
            'ConnectionStrings__Default': source_settings['ConnectionStrings']['Default'],
            'Infrastructure__Redis__Enabled': str(source_settings['Infrastructure']['Redis']['Enabled']).lower(),
            'Infrastructure__Redis__ConnectionString': source_settings['Infrastructure']['Redis']['ConnectionString'],
            'Security__KnownProxies__0': inspect('nginx')['NetworkSettings']['Networks'][NETWORK]['IPAddress'],
            'Swagger__OpenOnStartup': 'false',
            'Registration__PublicWebUrl': source_settings.get('Registration', {}).get('PublicWebUrl', ''),
        }
        # Optional server-only overrides, including business credentials; never upload local .env.
        overrides = ROOT / 'app.env'
        service = {'image': f'frame-backend:{version}', 'container_name': 'backend',
                   'restart': 'unless-stopped', 'environment': settings,
                   'volumes': [f'{data}:/data', f'{release}/appsettings.json:/data/appsettings.json:ro'],
                   'networks': ['existing']}
        # Compose interpolates dollar signs even in JSON values. Preserve literal credentials.
        service['environment'] = {key: value.replace('$', '$$') for key, value in settings.items()}
        # The bind mount retains host ownership. Only the backend UID needs read access.
        appsettings.chmod(0o600)
        os.chown(appsettings, 1654, 1654)
        if overrides.exists():
            service['env_file'] = [str(overrides)]
        write_json(candidate, {'services': {'backend': service}, 'networks': {'existing': {'external': True, 'name': NETWORK}}})
    if action in ('all', 'frontend'):
        web = assemble_frontend(release)
        (web / 'frame-release.txt').write_text(version)
        # Nginx workers run as nginx; release directories are private but copied files must be public.
        for path in web.rglob('*'):
            path.chmod(0o755 if path.is_dir() else 0o644)
        (release / 'index.html').chmod(0o644)
    print(f'[耗时] 回滚快照和发布配置准备：{time.monotonic() - phase:.1f} 秒', flush=True)
    db_sync = None
    activation_started = False
    backend_update_started = False
    try:
        phase = time.monotonic()
        if sync_requested:
            spec = importlib.util.spec_from_file_location('frame_database_sync', release / 'database-sync.py')
            module = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(module)
            if sync_payload['target']['database'] != deployment_catalog(release):
                raise RuntimeError('同步目标主库与应用使用的云端主库不一致')
            db_sync = module.DatabaseSync(release, version, sync_payload, inspect)
            print('[提示] 正在准备来源数据库副本；请保持本机应用停止写入。', flush=True)
            db_sync.prepare()
            activation_started = True
            if existing and inspect('backend')['State']['Running']:
                run('docker', 'stop', 'backend')
            db_sync.switch()
            print('[完成] 数据库已切换；云端原数据库已保留为备份。', flush=True)
        activation_started = True
        if action in ('all', 'backend'):
            backend_update_started = True
            compose(candidate)
        run('docker', 'cp', str(release / 'nginx.conf'), 'nginx:/etc/nginx/conf.d/default.conf')
        run('docker', 'exec', 'nginx', 'chmod', '644', '/etc/nginx/conf.d/default.conf')
        run('docker', 'exec', 'nginx', 'nginx', '-t')
        run('docker', 'exec', 'nginx', 'nginx', '-s', 'reload')
        if action in ('all', 'frontend'):
            activate_web(release)
        print(f'[耗时] 容器更新和前端切换：{time.monotonic() - phase:.1f} 秒', flush=True)
        phase = time.monotonic()
        ready(backend=True, version=version if action in ('all', 'frontend') else None)
        print(f'[耗时] 就绪检查：{time.monotonic() - phase:.1f} 秒', flush=True)
        if action in ('all', 'backend'):
            write_json(active, json.loads(candidate.read_text()))
        previous.write_text(version)
        if db_sync:
            db_sync.persist('committed')
        (release / 'committed').touch()
        print('[完成] Docker 更新成功，服务健康检查通过', flush=True)
    except Exception:
        if not activation_started:
            if db_sync:
                db_sync.rollback()
            raise
        print('发布启用失败，正在恢复应用快照', file=sys.stderr, flush=True)
        if backend_update_started:
            save_backend_logs(release)
        (release / 'committed').unlink(missing_ok=True)
        if db_sync:
            if existing and inspect('backend')['State']['Running']:
                run('docker', 'stop', 'backend')
            db_sync.rollback()
        restore(snapshot)
        if (snapshot / 'backend.json').exists():
            write_json(active, json.loads((snapshot / 'backend.json').read_text()))
        elif active.exists():
            active.unlink()
        previous.write_text((snapshot / 'previous-release').read_text())
        raise
    else:
        if db_sync:
            try:
                remaining = db_sync.cleanup_backups()
                if remaining:
                    print('[警告] 发布已成功，但部分旧数据库备份未能删除：' + ', '.join(remaining), file=sys.stderr, flush=True)
                else:
                    print('[完成] 本次同步产生的旧数据库备份已删除。', flush=True)
            except Exception as error:
                print('[警告] 发布已成功，但旧数据库备份清理失败，请检查数据库同步记录：' + str(error), file=sys.stderr, flush=True)
    finally:
        if db_sync:
            db_sync.close()


if __name__ == '__main__':
    try:
        main()
    except Exception as error:
        print(f'[错误] {error}', file=sys.stderr)
        sys.exit(1)
