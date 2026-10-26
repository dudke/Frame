#requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('all', 'frontend', 'backend')][string]$Target = 'all',
    [string]$Version,
    [string]$Rollback
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$server = 'root@8.134.213.31'
function Invoke-Checked {
    param([string]$Command, [string[]]$Arguments)
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command failed (exit $LASTEXITCODE)" }
}
try {
    if ($Rollback) {
        if ($Rollback -notmatch '^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,63}$') { throw 'Invalid rollback version' }
        Invoke-Checked ssh @('-o', 'BatchMode=yes', $server, "python3 /opt/frame/releases/$Rollback/deploy-cloud.py rollback $Rollback")
        exit 0
    }
    if ($Target -in @('all', 'backend')) {
        if (!(Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Docker Desktop is required to build the backend Linux image.' }
        $previousPreference = $ErrorActionPreference
        try {
            # Windows PowerShell 5.1 can treat native stderr as a terminating error.
            $ErrorActionPreference = 'Continue'
            $engine = @(& docker info --format '{{.OSType}}' 2>&1)
            $dockerExit = $LASTEXITCODE
        } finally { $ErrorActionPreference = $previousPreference }
        if ($dockerExit -ne 0) {
            throw 'Local Docker engine is unavailable. Open Docker Desktop, wait until the Linux engine is running, then retry npm run deploy. If Docker Desktop is already running, check docker context show and DOCKER_HOST/DOCKER_CONTEXT.'
        }
        if (($engine -join "`n").Trim() -ne 'linux') { throw 'Docker is using Windows containers. Switch Docker Desktop to Linux containers, then retry.' }
        Write-Host '[OK] Local Docker Linux engine is ready'
    }
    if (!$Version) { $Version = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8) }
    if ($Version -notmatch '^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,63}$') { throw 'Invalid version' }
    $stage = Join-Path $projectRoot ".validation/cloud-$Version"
    if (Test-Path -LiteralPath $stage) { throw 'Version already exists locally' }
    New-Item -ItemType Directory -Path $stage | Out-Null
    # Fail before building if the existing infrastructure is incompatible.
    Invoke-Checked ssh @('-o', 'BatchMode=yes', '-o', 'ConnectTimeout=10', $server, 'test -f /opt/frame/.env && docker network inspect frame_frame-network >/dev/null && docker inspect postgres redis rabbitmq nginx >/dev/null')
    if ($Target -in @('all', 'frontend')) {
        $oldApi = $env:VITE_API_BASE_URL
        $webRoot = Join-Path $projectRoot 'web'
        # Build and package the same release-specific directory using absolute paths.
        # This also prevents a separate local build/cleanup from replacing this release's dist.
        $dist = Join-Path $stage 'web-dist'
        Push-Location $webRoot
        try {
            $env:VITE_API_BASE_URL = '/api'
            if (!(Test-Path -LiteralPath (Join-Path $webRoot 'node_modules') -PathType Container)) { Invoke-Checked npm.cmd @('ci') }
            # Invoke the existing tasks directly: npm-run-all can consume Vite CLI options.
            Invoke-Checked npm.cmd @('run', 'type-check')
            Invoke-Checked npm.cmd @('run', 'build-only', '--', '--outDir', $dist)
            $index = Join-Path $dist 'index.html'
            $assets = Join-Path $dist 'assets'
            if (!(Test-Path -LiteralPath $index -PathType Leaf)) { throw "Missing Vue index: $index" }
            if (!(Test-Path -LiteralPath $assets -PathType Container)) { throw "Missing Vue assets: $assets" }
            Invoke-Checked tar @('-czf', (Join-Path $stage 'web.tar.gz'), '-C', $dist, '.')
            $archiveEntries = & tar -tzf (Join-Path $stage 'web.tar.gz')
            if ($LASTEXITCODE -ne 0 -or './index.html' -notin $archiveEntries -or !($archiveEntries -match '^\./assets/')) {
                throw "Invalid Vue archive: $(Join-Path $stage 'web.tar.gz')"
            }
        } finally { $env:VITE_API_BASE_URL = $oldApi; Pop-Location }
        Write-Host '[OK] Vue build completed'
    }
    if ($Target -in @('all', 'backend')) {
        $buildArgs = @('build', '--platform', 'linux/amd64', '-f', (Join-Path $PSScriptRoot 'Dockerfile'), '-t', "frame-backend:$Version")
        Invoke-Checked docker ($buildArgs + @($projectRoot))
        $platform = & docker image inspect "frame-backend:$Version" --format '{{.Os}}/{{.Architecture}}'
        if ($LASTEXITCODE -ne 0 -or $platform -ne 'linux/amd64') { throw 'Backend image platform mismatch' }
        Invoke-Checked docker @('save', '-o', (Join-Path $stage 'backend.tar'), "frame-backend:$Version")
        # Source JSON contains development credentials: strip comments and clear secrets before upload.
        $json = [IO.File]::ReadAllText((Join-Path $projectRoot 'api/appsettings.json'))
        $json = [regex]::Replace($json, '"(?:\\.|[^"\\])*"|//[^\r\n]*|/\*[\s\S]*?\*/', [Text.RegularExpressions.MatchEvaluator]{
            param($m)
            if ($m.Value.StartsWith('"')) { return $m.Value }; return ''
        })
        $settings = $json | ConvertFrom-Json
        $settings.ConnectionStrings.Default = ''
        $settings.Jwt.SigningKey = ''
        $settings.Wechat.AppSecret = ''
        $settings.Database.MigrateOnStartup = $false
        [IO.File]::WriteAllText((Join-Path $stage 'appsettings.json'), ($settings | ConvertTo-Json -Depth 100), [Text.UTF8Encoding]::new($false))
        Write-Host '[OK] .NET Linux image built'
    }
    Copy-Item (Join-Path $PSScriptRoot 'deploy-cloud.py') $stage
    Copy-Item (Join-Path $PSScriptRoot 'nginx.conf') $stage
    $manifest = @{}
    Get-ChildItem -LiteralPath $stage -File | ForEach-Object { $manifest[$_.Name] = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }
    [IO.File]::WriteAllText((Join-Path $stage 'checksums.json'), ($manifest | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
    Invoke-Checked ssh @('-o', 'BatchMode=yes', $server, "mkdir -p /opt/frame/releases && mkdir /opt/frame/releases/$Version")
    foreach ($file in Get-ChildItem -LiteralPath $stage -File) {
        Invoke-Checked scp @('-o', 'BatchMode=yes', $file.FullName, "${server}:/opt/frame/releases/$Version/$($file.Name)")
    }
    Invoke-Checked ssh @('-o', 'BatchMode=yes', $server, "python3 /opt/frame/releases/$Version/deploy-cloud.py $Target $Version")
    Write-Host "[OK] Release $Version completed: http://8.134.213.31"
    exit 0
} catch { Write-Error $_; exit 1 }
