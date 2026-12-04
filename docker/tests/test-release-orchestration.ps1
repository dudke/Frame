# Exercise orchestration with local mock commands; no server is contacted.
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('frame-orchestration-test-' + [guid]::NewGuid().ToString('N'))
$oldPath = $env:PATH
$oldServer = $env:FRAME_DEPLOY_SERVER
$env:FRAME_DEPLOY_SERVER = 'test@example.invalid'
try {
    New-Item -ItemType Directory -Path $root | Out-Null
    Copy-Item (Join-Path $PSScriptRoot '../publish-cloud.ps1') $root
    [IO.File]::WriteAllText((Join-Path $root 'deploy-cloud.py'), 'mock')
    [IO.File]::WriteAllText((Join-Path $root 'database-sync.py'), 'mock')
    [IO.File]::WriteAllText((Join-Path $root 'nginx.conf'), 'mock')
    @'
param($Target,$Stage,$Server,[switch]$FullBackend,[switch]$FullFrontend)
if ($Target -eq 'backend') { Start-Sleep -Seconds 7 } else { Start-Sleep -Seconds 1 }
if ($env:FRAME_TEST_FAIL -eq 'build' -or ($env:FRAME_TEST_FAIL -eq 'backend' -and $Target -eq 'backend')) { throw 'mock build failure' }
if ($Target -eq 'frontend') { $names = @('web.tar.gz','frontend-files.json') }
else { $names = @('backend-files.json','backend-target.json','backend.tar.gz','Dockerfile','appsettings.json') }
foreach ($name in $names) { [IO.File]::WriteAllText((Join-Path $Stage $name), 'mock') }
Add-Content -LiteralPath $env:FRAME_TEST_LOG -Value "build-$Target-done fullBackend=$FullBackend fullFrontend=$FullFrontend"
[pscustomobject]@{ReleaseBuild=$Target;Seconds=1}
'@ | Set-Content -Encoding UTF8 (Join-Path $root 'build-cloud-release.ps1')
    @'
function Read-CloudDeploymentSettings { param($Path) [pscustomobject]@{ Settings = @{ Swagger = @{ Enabled = $false } }; FullBackend = $false } }
function Read-FullPublishSetting { param($Path) return ($env:FRAME_TEST_FULL -eq 'true') }
function Read-DatabaseSyncSetting { param($Path) return ($env:FRAME_TEST_SYNC -eq 'true') }
function Read-DatabaseSyncConnections { param($Path) return @{ Source = 'source'; Target = 'target' } }
function Convert-DatabaseSyncConnection { param($Builder) return @{ host='127.0.0.1'; port=5432; database='Frame'; user='test'; password='test' } }
'@ | Set-Content -Encoding UTF8 (Join-Path $root 'cloud-settings.ps1')
    @'
@echo off
echo ssh %*>>"%FRAME_TEST_LOG%"
echo %* | findstr /c:"test -f" >nul
if not errorlevel 1 if "%FRAME_TEST_FAIL%"=="check" exit /b 1
exit /b 0
'@ | Set-Content -Encoding ASCII (Join-Path $root 'ssh.cmd')
    @'
@echo off
echo scp %*>>"%FRAME_TEST_LOG%"
if "%FRAME_TEST_FAIL%"=="upload" exit /b 1
exit /b 0
'@ | Set-Content -Encoding ASCII (Join-Path $root 'scp.cmd')
    $env:PATH = $root + [IO.Path]::PathSeparator + $oldPath
    $env:FRAME_TEST_LOG = Join-Path $root 'calls.log'
    $env:FRAME_TEST_SYNC = 'false'
    foreach ($scenario in @('success','check','build','upload')) {
        $env:FRAME_TEST_FAIL = $scenario
        if (Test-Path $env:FRAME_TEST_LOG) { Remove-Item -LiteralPath $env:FRAME_TEST_LOG }
        $ErrorActionPreference = 'Continue'
        $output = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'publish-cloud.ps1') -Target frontend -Version 'test-release' 2>&1
        $code = $LASTEXITCODE
        $ErrorActionPreference = 'Stop'
        $calls = if (Test-Path $env:FRAME_TEST_LOG) { Get-Content $env:FRAME_TEST_LOG -Raw } else { '' }
        if ($scenario -eq 'success') {
            if ($code -ne 0 -or @($calls -split "`n" | Where-Object { $_ -match '^scp ' }).Count -ne 2 -or $calls -notmatch 'checksums.json' -or $calls -notmatch 'deploy-cloud.py frontend test-release' -or $calls -match 'scp -B -l') { throw "Success path failed: $output`n$calls" }
        } elseif ($scenario -in @('check','build')) {
            if ($code -eq 0 -or ($scenario -eq 'check' -and $calls -match '(^|\n)scp ') -or $calls -match 'deploy-cloud.py frontend') { throw "Server check or build failure was not stopped: $output`n$calls" }
        } else {
            if ($code -eq 0 -or $calls -notmatch '(^|\n)scp ' -or $calls -match 'deploy-cloud.py frontend') { throw "Upload failure was not stopped: $output`n$calls" }
        }
        Write-Host "PASS: $scenario"
    }
    $env:FRAME_TEST_FAIL = 'success'
    Remove-Item -LiteralPath $env:FRAME_TEST_LOG -ErrorAction SilentlyContinue
    $ErrorActionPreference = 'Continue'
    $output = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'publish-cloud.ps1') -Target all -Version 'test-release' 2>&1
    $code = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    $calls = Get-Content -LiteralPath $env:FRAME_TEST_LOG -Raw
    if ($code -ne 0 -or $calls.IndexOf('web.tar.gz') -lt 0 -or $calls.IndexOf('web.tar.gz') -gt $calls.IndexOf('build-backend-done') -or $calls -notmatch 'deploy-cloud.py all test-release') {
        throw "Early upload or final activation failed: $output`n$calls"
    }
    Write-Host 'PASS: frontend upload overlaps backend build'
    $env:FRAME_TEST_FULL = 'true'
    Remove-Item -LiteralPath $env:FRAME_TEST_LOG -ErrorAction SilentlyContinue
    $output = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'publish-cloud.ps1') -Target all -Version 'test-release' 2>&1
    $calls = Get-Content -LiteralPath $env:FRAME_TEST_LOG -Raw
    if ($LASTEXITCODE -ne 0 -or $calls -notmatch 'build-frontend-done fullBackend=True fullFrontend=True' -or $calls -notmatch 'build-backend-done fullBackend=True fullFrontend=True') { throw "Full publish switches were not propagated: $output`n$calls" }
    Write-Host 'PASS: full publish reaches both builds'
    $env:FRAME_TEST_FULL = 'false'
    $env:FRAME_TEST_SYNC = 'true'
    Remove-Item -LiteralPath $env:FRAME_TEST_LOG -ErrorAction SilentlyContinue
    $output = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'publish-cloud.ps1') -Target all -Version 'test-release' 2>&1
    $code = $LASTEXITCODE
    $calls = Get-Content -LiteralPath $env:FRAME_TEST_LOG -Raw
    if ($code -ne 0 -or $calls -notmatch 'database-sync.py' -or $calls -notmatch 'ExitOnForwardFailure=yes' -or $calls -notmatch 'sync-database') { throw "Database sync orchestration failed: $output`n$calls" }
    Write-Host 'PASS: database sync creates tunnel and invokes activation'
    $env:FRAME_TEST_SYNC = 'false'
    $env:FRAME_TEST_FAIL = 'backend'
    Remove-Item -LiteralPath $env:FRAME_TEST_LOG -ErrorAction SilentlyContinue
    $ErrorActionPreference = 'Continue'
    $output = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'publish-cloud.ps1') -Target all -Version 'test-release' 2>&1
    $code = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    $calls = Get-Content -LiteralPath $env:FRAME_TEST_LOG -Raw
    if ($code -eq 0 -or $calls -notmatch 'web.tar.gz' -or $calls -match 'deploy-cloud.py all test-release') {
        throw "Backend failure after early upload was not stopped: $output`n$calls"
    }
    Write-Host 'PASS: backend failure after early upload does not activate'
} finally {
    $env:PATH = $oldPath
    $env:FRAME_DEPLOY_SERVER = $oldServer
    Remove-Item Env:FRAME_TEST_LOG,Env:FRAME_TEST_FAIL,Env:FRAME_TEST_FULL,Env:FRAME_TEST_SYNC -ErrorAction SilentlyContinue
    $resolved = [IO.Path]::GetFullPath($root)
    $allowed = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    if (!$resolved.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $resolved) -notmatch '^frame-orchestration-test-[a-f0-9]{32}$') { throw 'Unsafe fixture path' }
    Remove-Item -LiteralPath $resolved -Recurse -Force -ErrorAction SilentlyContinue
}
