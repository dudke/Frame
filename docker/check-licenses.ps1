#requires -Version 5.1
# Check the resolved dependency graph after dotnet restore / npm ci. No build or network access.
[CmdletBinding()]
param(
    [string]$AssetsPath,
    [string]$ReportPath
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$AssetsPath) { $AssetsPath = Join-Path $root 'api/obj/project.assets.json' }
$allowed = @('MIT', 'Apache-2.0', 'BSD-2-Clause', 'BSD-3-Clause', 'ISC', '0BSD', 'PostgreSQL',
    'MPL-2.0', 'CC-BY-4.0', 'Unlicense', 'BlueOak-1.0.0', '(MPL-2.0 OR Apache-2.0)')
$rows = @()
$assets = [IO.File]::ReadAllText($AssetsPath) | ConvertFrom-Json
foreach ($entry in $assets.libraries.PSObject.Properties) {
    if ($entry.Value.type -ne 'package') { continue }
    $spec = $null
    foreach ($folder in $assets.packageFolders.PSObject.Properties.Name) {
        $path = Join-Path $folder $entry.Value.path
        if (Test-Path -LiteralPath $path) {
            $spec = Get-ChildItem -LiteralPath $path -Filter '*.nuspec' | Select-Object -First 1
            if ($spec) { break }
        }
    }
    if (!$spec) { throw "Missing package metadata: $($entry.Name). Run dotnet restore first." }
    [xml]$xml = [IO.File]::ReadAllText($spec.FullName)
    $metadata = $xml.package.metadata
    $license = [string]$metadata.license.'#text'
    # Legacy SqlSugar metadata declares Apache 2.0 by URL rather than SPDX expression.
    if (!$license -and [string]$metadata.licenseUrl -match '^https?://www\.apache\.org/licenses/LICENSE-2\.0(\.html)?/?$') {
        $license = 'Apache-2.0'
    }
    $rows += [pscustomobject]@{ Ecosystem = 'NuGet'; Package = $entry.Name; License = $license }
}
# npm lockfiles contain an empty root key which Windows PowerShell 5.1 cannot parse.
$nodeScript = @'
const fs = require('node:fs');
const path = require('node:path');
const root = process.argv[1];
const lock = JSON.parse(fs.readFileSync(path.join(root, 'package-lock.json'), 'utf8'));
const rows = [];
for (const [name, entry] of Object.entries(lock.packages)) {
  if (!name) continue;
  let license = entry.license;
  if (!license) {
    const file = path.join(root, name, 'package.json');
    if (fs.existsSync(file)) {
      const pkg = JSON.parse(fs.readFileSync(file, 'utf8'));
      if (pkg.version !== entry.version) throw new Error('Installed version mismatch: ' + name);
      license = pkg.license || (pkg.licenses?.length === 1 ? pkg.licenses[0].type : null);
    }
  }
  rows.push({ Ecosystem: 'npm', Package: name + '@' + entry.version, License: license || '' });
}
process.stdout.write(JSON.stringify(rows));
'@
$npmRows = & node -e $nodeScript (Join-Path $root 'web')
if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect npm license metadata' }
$npmEntries = $npmRows | ConvertFrom-Json
foreach ($entry in $npmEntries) { $rows += $entry }
if ($ReportPath) {
    $fullReportPath = [IO.Path]::GetFullPath($ReportPath)
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($fullReportPath)) | Out-Null
    [IO.File]::WriteAllText($fullReportPath, ($rows | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))
}
$unknown = @($rows | Where-Object { $_.License -notin $allowed })
if ($unknown.Count) {
    $unknown | Format-Table Ecosystem, Package, License -AutoSize
    throw 'Unreviewed license found. Review or replace it before release; do not silently extend the allowlist.'
}
$rows | Group-Object Ecosystem, License | Select-Object Name, Count | Format-Table -AutoSize
Write-Host '[OK] Resolved package licenses are in the reviewed free-commercial-use list.'
