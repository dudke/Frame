# Exercises the actual packaging block with a mocked inventory; never connects to SSH.
$ErrorActionPreference = 'Stop'
$dockerRoot = Split-Path -Parent $PSScriptRoot
$workspace = Split-Path -Parent $dockerRoot
foreach ($scriptName in @('publish.ps1', 'publish-cloud.ps1', 'build-cloud-release.ps1')) {
    $parseErrors = $null
    $tokens = $null
    [void][Management.Automation.Language.Parser]::ParseFile((Join-Path $dockerRoot $scriptName), [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors) { throw ($parseErrors | Out-String) }
}
$source = [IO.File]::ReadAllText((Join-Path $dockerRoot 'build-cloud-release.ps1'))
$start = $source.IndexOf('        $files = @{}', $source.IndexOf('        $backendWatch ='))
$end = $source.IndexOf("        Copy-Item -LiteralPath (Join-Path `$PSScriptRoot 'Dockerfile')", $start)
$pack = [scriptblock]::Create($source.Substring($start, $end - $start).Replace("(Join-Path `$PSScriptRoot 'deploy-cloud.py')", "(Join-Path `$dockerRoot 'deploy-cloud.py')"))
function Get-Sha256Hex([string]$Path) { return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }
function Invoke-Checked {
    param([string]$Command, [string[]]$Arguments)
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command failed: $LASTEXITCODE" }
}
function ssh {
    [CmdletBinding(PositionalBinding = $false)]
    param([Parameter(ValueFromPipeline)]$InputObject, [Parameter(Position = 0, ValueFromRemainingArguments)]$Arguments)
    process { }
    end { $global:LASTEXITCODE = 0; $script:inventory }
}
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('frame-pack-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
try {
    $publish = Join-Path $fixture 'publish'
    New-Item -ItemType Directory -Path (Join-Path $publish 'nested') | Out-Null
    [IO.File]::WriteAllText((Join-Path $publish 'API.dll'), 'application')
    [IO.File]::WriteAllText((Join-Path $publish 'nested/native.so'), 'dependency')
    $baseFiles = @{}
    foreach ($file in Get-ChildItem -LiteralPath $publish -Recurse -File) {
        $baseFiles[$file.FullName.Substring($publish.Length + 1).Replace('\', '/')] = (Get-FileHash -LiteralPath $file.FullName).Hash.ToLowerInvariant()
    }
    foreach ($scenario in @('first', 'unchanged', 'case-renamed', 'changed', 'full')) {
        $stage = Join-Path $fixture $scenario
        New-Item -ItemType Directory -Path $stage | Out-Null
        $FullBackend = $scenario -eq 'full'
        $script:inventory = @{version = 'base'; files = $baseFiles} | ConvertTo-Json
        if ($scenario -eq 'first') { $script:inventory = '{"version":null,"files":{}}' }
        $baseline = if ($FullBackend) { $null } else { $script:inventory | ConvertFrom-Json }
        if ($scenario -eq 'case-renamed') {
            # Same bytes under a differently cased Linux path are not reusable.
            $baseline.files.PSObject.Properties.Remove('nested/native.so')
            $baseline.files | Add-Member -NotePropertyName 'nested/Native.so' -NotePropertyValue $baseFiles['nested/native.so']
        }
        if ($scenario -eq 'changed') { [IO.File]::WriteAllText((Join-Path $publish 'API.dll'), 'updated application') }
        & $pack
        $expected = switch ($scenario) { 'first' {2} 'unchanged' {0} 'case-renamed' {1} 'changed' {1} 'full' {2} }
        $entries = @(& tar -tzf (Join-Path $stage 'backend.tar.gz') | Where-Object { $_ })
        if ($entries.Count -ne $expected) { throw "$scenario archive contains $($entries.Count) files, expected $expected" }
        if ($scenario -eq 'case-renamed' -and $entries[0] -cne './nested/native.so') { throw 'Case-only rename must be uploaded with the exact Linux path' }
        $manifest = [IO.File]::ReadAllText((Join-Path $stage 'backend-files.json')) | ConvertFrom-Json
        if (@($manifest.files.PSObject.Properties).Count -ne 2) { throw 'Incomplete file manifest' }
        if ($scenario -eq 'full' -and $manifest.base_version) { throw 'Full package depends on base' }
        Write-Host "PASS: $scenario"
    }
} finally {
    $resolved = [IO.Path]::GetFullPath($fixture)
    $allowed = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    if (!$resolved.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $resolved) -notmatch '^frame-pack-test-[a-f0-9]{32}$') { throw 'Unsafe fixture path' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
