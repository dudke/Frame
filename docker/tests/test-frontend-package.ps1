# Exercise actual frontend packaging with mock npm and inventory, no network access.
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('frame-web-package-test-' + [guid]::NewGuid().ToString('N'))
$oldPath = $env:PATH
$stages = @()
try {
    New-Item -ItemType Directory -Path $root | Out-Null
    @'
@echo off
if "%2"=="type-check" exit /b 0
if not "%2"=="build-only" exit /b 1
mkdir "%5\assets" >nul 2>&1
echo index>"%5\index.html"
echo %FRAME_TEST_ASSET%>"%5\assets\%FRAME_TEST_ASSET_NAME%"
exit /b 0
'@ | Set-Content -Encoding ASCII (Join-Path $root 'npm.cmd')
    @'
@echo off
type "%FRAME_TEST_INVENTORY%"
exit /b 0
'@ | Set-Content -Encoding ASCII (Join-Path $root 'ssh.cmd')
    $env:PATH = $root + [IO.Path]::PathSeparator + $oldPath
    $env:FRAME_TEST_INVENTORY = Join-Path $root 'inventory.json'
    $env:FRAME_TEST_ASSET = 'first'
    $env:FRAME_TEST_ASSET_NAME = 'main.js'
    [IO.File]::WriteAllText($env:FRAME_TEST_INVENTORY, '{"version":null,"files":{}}')
    foreach ($scenario in @('full','unchanged','forced','case-renamed','changed')) {
        $stage = Join-Path ([IO.Path]::GetTempPath()) ('frame-deploy-' + [guid]::NewGuid().ToString('N'))
        $stages += $stage
        New-Item -ItemType Directory -Path $stage | Out-Null
        $env:FRAME_TEST_ASSET_NAME = if ($scenario -eq 'case-renamed') { 'Main.js' } else { 'main.js' }
        if ($scenario -eq 'changed') { $env:FRAME_TEST_ASSET = 'second' }
        & (Join-Path $PSScriptRoot '../build-cloud-release.ps1') -Target frontend -Stage $stage -Server 'mock' -FullFrontend:($scenario -eq 'forced') | Out-Null
        $entries = @(& tar -tzf (Join-Path $stage 'web.tar.gz') | Where-Object { $_ })
        $expected = switch ($scenario) { 'full' {2} 'unchanged' {0} 'forced' {2} 'case-renamed' {1} 'changed' {1} }
        if ($LASTEXITCODE -ne 0 -or $entries.Count -ne $expected) { throw "$scenario archive contains $($entries.Count) files, expected $expected" }
        $manifest = [IO.File]::ReadAllText((Join-Path $stage 'frontend-files.json')) | ConvertFrom-Json
        if ($scenario -eq 'forced' -and $null -ne $manifest.base_version) { throw 'Full frontend must not depend on a baseline' }
        if (@($manifest.files.PSObject.Properties).Count -ne 2) { throw 'Frontend manifest is incomplete' }
        if ($scenario -eq 'changed' -and $entries[0] -ne './assets/main.js') { throw 'Wrong changed file' }
        if ($scenario -eq 'case-renamed' -and $entries[0] -cne './assets/Main.js') { throw 'Case-only rename must be uploaded with the exact Linux path' }
        if ($scenario -eq 'full') {
            [IO.File]::WriteAllText($env:FRAME_TEST_INVENTORY, (@{version='base'; files=$manifest.files} | ConvertTo-Json -Depth 5))
        }
        Write-Host "PASS: frontend $scenario"
    }
} finally {
    $env:PATH = $oldPath
    Remove-Item Env:FRAME_TEST_INVENTORY,Env:FRAME_TEST_ASSET,Env:FRAME_TEST_ASSET_NAME -ErrorAction SilentlyContinue
    $allowed = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    foreach ($path in @($root) + $stages) {
        $resolved = [IO.Path]::GetFullPath($path)
        if (!$resolved.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $resolved) -notmatch '^frame-(web-package-test|deploy)-[a-f0-9]{32}$') { throw 'Unsafe fixture path' }
        Remove-Item -LiteralPath $resolved -Recurse -Force -ErrorAction SilentlyContinue
    }
}
