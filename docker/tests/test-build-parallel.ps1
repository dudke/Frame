# Exercise the real parallel task runner with local mock commands only.
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('frame-parallel-test-' + [guid]::NewGuid().ToString('N'))
$oldPath = $env:PATH
try {
    New-Item -ItemType Directory -Path $root | Out-Null
    $tokens = $null; $errors = $null
    $ast = [Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot '../build-cloud-release.ps1'), [ref]$tokens, [ref]$errors)
    if ($errors) { throw ($errors | Out-String) }
    $function = $ast.Find({ param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Invoke-ParallelTasks' }, $true)
    Invoke-Expression $function.Extent.Text
    @'
@echo off
if "%1"=="fail" exit /b 9
echo command-ok %*
exit /b 0
'@ | Set-Content -Encoding ASCII (Join-Path $root 'mock.cmd')
    @'
@echo off
if "%FRAME_TEST_INVENTORY_FAIL%"=="1" exit /b 7
echo {"version":null,"files":{}}
exit /b 0
'@ | Set-Content -Encoding ASCII (Join-Path $root 'ssh.cmd')
    $source = Join-Path $root 'source.py'
    [IO.File]::WriteAllText($source, 'mock')
    $env:PATH = $root + [IO.Path]::PathSeparator + $oldPath
    $tasks = @(
        @{ Name='publish'; Command='mock.cmd'; Arguments=@('ok','argument with spaces') },
        @{ Name='inventory'; Source=$source; Options=@('-o','BatchMode=yes'); Server='example' }
    )
    $env:FRAME_TEST_INVENTORY_FAIL = '0'
    $result = Invoke-ParallelTasks $tasks
    if ($result.Count -ne 2 -or (($result.inventory.Lines -join '') | ConvertFrom-Json).files -eq $null) { throw 'Parallel inventory result missing' }
    Write-Host 'PASS: parallel command and inventory success'
    foreach ($failure in @('command','inventory')) {
        $tasks[0].Arguments = if ($failure -eq 'command') { @('fail') } else { @('ok') }
        $env:FRAME_TEST_INVENTORY_FAIL = if ($failure -eq 'inventory') { '1' } else { '0' }
        $failed = $false
        try { $null = Invoke-ParallelTasks $tasks } catch { $failed = $true }
        if (!$failed) { throw "Failed $failure was accepted" }
        Write-Host "PASS: $failure failure stops parallel tasks"
    }
} finally {
    $env:PATH = $oldPath
    Remove-Item Env:FRAME_TEST_INVENTORY_FAIL -ErrorAction SilentlyContinue
    $resolved = [IO.Path]::GetFullPath($root)
    $allowed = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    if (!$resolved.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $resolved) -notmatch '^frame-parallel-test-[a-f0-9]{32}$') { throw 'Unsafe fixture path' }
    Remove-Item -LiteralPath $resolved -Recurse -Force -ErrorAction SilentlyContinue
}
