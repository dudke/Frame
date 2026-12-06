#requires -Version 5.1
param([string]$Python = 'python')

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'cloud-settings.ps1')
$root = Split-Path -Parent $PSScriptRoot
$connections = Read-DatabaseSyncConnections -Path (Join-Path $root 'api/appsettings.json')
$payload = @{
    source = Convert-DatabaseSyncConnection $connections.Source
    target = Convert-DatabaseSyncConnection $connections.Target
}
$null = Get-Command $Python -ErrorAction Stop
$outputEncodingBefore = $OutputEncoding
try {
    $OutputEncoding = New-Object System.Text.UTF8Encoding $false
    $payload | ConvertTo-Json -Compress | & $Python -X utf8 (Join-Path $PSScriptRoot 'database-sync.py') --pull-local (Join-Path $root 'tmp/database-pull')
    if ($LASTEXITCODE -ne 0) { throw "拉取云端数据库失败（退出码 $LASTEXITCODE）。" }
} finally {
    $OutputEncoding = $outputEncodingBefore
}
