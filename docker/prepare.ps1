#requires -Version 5.1
# 兼容 Windows PowerShell 5.1 读取带注释的唯一源码配置
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$settingsPath = Join-Path $projectRoot 'api/appsettings.json'
foreach ($relative in @('api/.secrets', 'api/storage', 'api/logs')) {
    New-Item -ItemType Directory -Path (Join-Path $projectRoot $relative) -Force | Out-Null
}
if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot '.env'))) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '.env.example') -Destination (Join-Path $PSScriptRoot '.env')
    Write-Host 'Created .env Fill the local credentials before deployment'
}
$envPath = Join-Path $PSScriptRoot '.env'
$envContent = [IO.File]::ReadAllText($envPath)
if ($envContent -notmatch "(?m)^FRAME_JWT_SIGNING_KEY='[^']{32,}'\r?$") {
    # 仅移除字符串外的 JSON 注释 保留网址和字符串中的转义字符
    $settingsJson = [IO.File]::ReadAllText($settingsPath)
    $settingsJson = [regex]::Replace($settingsJson, '"(?:\\.|[^"\\])*"|//[^\r\n]*|/\*[\s\S]*?\*/', [Text.RegularExpressions.MatchEvaluator]{
        param($match)
        if ($match.Value.StartsWith('"')) { return $match.Value }
        return [regex]::Replace($match.Value, '[^\r\n]', ' ')
    })
    $sourceSettings = $settingsJson | ConvertFrom-Json
    $jwtKey = [string]$sourceSettings.Jwt.SigningKey
    $keyPath = Join-Path $projectRoot 'api/.secrets/jwt.key'
    if ([string]::IsNullOrWhiteSpace($jwtKey) -and (Test-Path -LiteralPath $keyPath)) { $jwtKey = [IO.File]::ReadAllText($keyPath).Trim() }
    if ([string]::IsNullOrWhiteSpace($jwtKey)) {
        $bytes = New-Object byte[] 32
        $random = [Security.Cryptography.RandomNumberGenerator]::Create()
        try { $random.GetBytes($bytes) } finally { $random.Dispose() }
        $jwtKey = [Convert]::ToBase64String($bytes)
    }
    if ([Text.Encoding]::UTF8.GetByteCount($jwtKey) -lt 32) { throw 'Existing JWT signing key is too short' }
    $line = "FRAME_JWT_SIGNING_KEY='" + $jwtKey.Replace("'", "\'") + "'"
    if ($envContent -match '(?m)^FRAME_JWT_SIGNING_KEY=.*$') { $envContent = [regex]::Replace($envContent, '(?m)^FRAME_JWT_SIGNING_KEY=.*$', [Text.RegularExpressions.MatchEvaluator]{param($match) $line}) }
    else { $envContent += [Environment]::NewLine + $line + [Environment]::NewLine }
    [IO.File]::WriteAllText($envPath, $envContent, [Text.UTF8Encoding]::new($false))
}
Write-Host 'Persistent directories and deployment credentials ready'
