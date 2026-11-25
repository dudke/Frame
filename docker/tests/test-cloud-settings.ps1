# Configuration selection tests. No network calls or server writes.
$ErrorActionPreference = 'Stop'
$dockerRoot = Split-Path -Parent $PSScriptRoot
$workspace = Split-Path -Parent $dockerRoot
. (Join-Path $dockerRoot 'cloud-settings.ps1')
function Assert-True($Condition, [string]$Message) { if (!$Condition) { throw $Message } }
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('frame-settings-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path (Join-Path $fixture 'api') -Force | Out-Null
$configPath = Join-Path $fixture 'api/appsettings.json'
$sample = @'
{
  // Comment markers inside string values must survive.
  "Deployment": {
    "FullPublish": false,
    "SyncDatabase": false,
    "FullBackend": false,
    "Cloud": {
      "ConnectionStrings": {"Default": "Host=postgres;Database=CloudFrame;Username=cloud;Password=secret$with//slashes"},
      "Infrastructure": {"Redis": {"Enabled": true, "ConnectionString": "redis:6379,password=cloud$pass,abortConnect=false"}}
    }
  },
  "ConnectionStrings": {"Default": "Host=localhost;Database=LocalFrame;Username=local;Password=local"},
  "Infrastructure": {"Redis": {"Enabled": false, "ConnectionString": "localhost:6379"}},
  "Registration": {"PublicWebUrl": "https://example.test/path//segment"},
  "Jwt": {"SigningKey": "local-key"},
  "Wechat": {"AppSecret": "local-secret"}
}
'@
try {
    [IO.File]::WriteAllText($configPath, $sample)
    $result = Read-CloudDeploymentSettings $configPath
    $syncConnections = Read-DatabaseSyncConnections $configPath
    Assert-True ($syncConnections.Source['Database'] -eq 'LocalFrame') 'Sync source fallback is wrong'
    Assert-True ($syncConnections.Target['Database'] -eq 'CloudFrame') 'Sync target fallback is wrong'
    $custom = $sample.Replace('"SyncDatabase": false,', '"SyncDatabase": false, "DatabaseSync": {"SourceConnectionString":"Host=source;Database=SourceFrame", "TargetConnectionString":"Host=target;Database=TargetFrame"},')
    [IO.File]::WriteAllText($configPath, $custom)
    $syncConnections = Read-DatabaseSyncConnections $configPath
    Assert-True ($syncConnections.Source['Database'] -eq 'SourceFrame' -and $syncConnections.Target['Database'] -eq 'TargetFrame') 'Custom sync connections ignored'
    [IO.File]::WriteAllText($configPath, $custom.Replace('Database=TargetFrame', 'Database=postgres'))
    $rejected = $false
    try { $null = Read-DatabaseSyncConnections $configPath } catch { $rejected = $true }
    Assert-True $rejected 'System sync database accepted'
    [IO.File]::WriteAllText($configPath, $sample)
    Assert-True (!(Read-FullPublishSetting $configPath)) 'Full publish should default to false'
    Assert-True (!(Read-DatabaseSyncSetting $configPath)) 'Database sync should default to false'
    [IO.File]::WriteAllText($configPath, $sample.Replace('"SyncDatabase": false', '"SyncDatabase": true'))
    Assert-True (Read-DatabaseSyncSetting $configPath) 'Database sync true was ignored'
    [IO.File]::WriteAllText($configPath, $sample.Replace('"SyncDatabase": false', '"SyncDatabase": "true"'))
    $rejected = $false
    try { $null = Read-DatabaseSyncSetting $configPath } catch { $rejected = $true }
    Assert-True $rejected 'Invalid database sync setting was accepted'
    [IO.File]::WriteAllText($configPath, $sample)
    [IO.File]::WriteAllText($configPath, $sample.Replace('"FullPublish": false', '"FullPublish": true'))
    Assert-True (Read-FullPublishSetting $configPath) 'Full publish true was ignored'
    [IO.File]::WriteAllText($configPath, $sample.Replace('"FullPublish": false', '"FullPublish": "true"'))
    $rejected = $false
    try { $null = Read-FullPublishSetting $configPath } catch { $rejected = $true }
    Assert-True $rejected 'Invalid full publish setting was accepted'
    [IO.File]::WriteAllText($configPath, $sample)
    Assert-True (!$result.FullBackend) 'Default incremental setting was lost'
    Assert-True ($result.Catalog -eq 'CloudFrame') 'Used the local database'
    Assert-True ($result.Settings.ConnectionStrings.Default.Contains('Host=postgres')) 'Cloud PostgreSQL was not selected'
    Assert-True ($result.Settings.ConnectionStrings.Default.Contains('secret$with//slashes')) 'Password content changed'
    Assert-True ($result.Settings.Infrastructure.Redis.Enabled -eq $true) 'Cloud Redis switch was not selected'
    Assert-True ($result.Settings.Infrastructure.Redis.ConnectionString -eq 'redis:6379,password=cloud$pass,abortConnect=false') 'Cloud Redis string changed'
    Assert-True ($result.Settings.Registration.PublicWebUrl -eq 'https://example.test/path//segment') 'URL corrupted by comment removal'
    Assert-True (!$result.Settings.PSObject.Properties['Deployment']) 'Deployment alternatives leaked into runtime config'
    Assert-True (!$result.Settings.Jwt.SigningKey -and !$result.Settings.Wechat.AppSecret) 'Local secrets were copied'
    Assert-True ([IO.File]::ReadAllText($configPath) -ceq $sample) 'Local source settings were modified'
    Write-Host 'PASS: cloud selection, comments, local settings, and secret separation'

    foreach ($invalid in @(
        $sample.Replace('"FullBackend": false', '"FullBackend": "false"'),
        $sample.Replace('Database=CloudFrame', 'Database=postgres'),
        $sample.Replace('Database=CloudFrame;', ''),
        $sample.Replace('"Enabled": true', '"Enabled": "true"'),
        $sample.Replace('redis:6379,password=cloud$pass,abortConnect=false', '')
    )) {
        [IO.File]::WriteAllText($configPath, $invalid)
        $rejected = $false
        try { $null = Read-CloudDeploymentSettings $configPath } catch { $rejected = $true }
        Assert-True $rejected 'Invalid cloud config was accepted'
    }
    Write-Host 'PASS: five invalid configuration cases rejected'

    $source = [IO.File]::ReadAllText((Join-Path $dockerRoot 'publish-cloud.ps1'))
    $start = $source.IndexOf("        . (Join-Path `$PSScriptRoot 'cloud-settings.ps1')")
    $end = $source.IndexOf('        if (!(Get-Command dotnet', $start)
    $block = $source.Substring($start, $end - $start).Replace('$PSScriptRoot', '$dockerRoot')
    $resolve = [scriptblock]::Create("param([switch]`$FullBackend)`n" + $block + "`n[bool]`$FullBackend")
    $projectRoot = $fixture
    [IO.File]::WriteAllText($configPath, $sample)
    Assert-True ((& $resolve) -eq $false) 'Config false did not select incremental packaging'
    [IO.File]::WriteAllText($configPath, $sample.Replace('"FullBackend": false', '"FullBackend": true'))
    Assert-True ((& $resolve) -eq $true) 'Config true did not select full packaging'
    Assert-True ((& $resolve -FullBackend:$false) -eq $false) 'Explicit CLI override false was ignored'
    [IO.File]::WriteAllText($configPath, $sample)
    Assert-True ((& $resolve -FullBackend) -eq $true) 'Explicit CLI full override was ignored'
    Write-Host 'PASS: configured packaging mode and explicit command overrides'

    $actual = Read-CloudDeploymentSettings (Join-Path $workspace 'api/appsettings.json')
    Assert-True ($actual.Settings.ConnectionStrings.Default -match 'Host=postgres;') 'Actual PostgreSQL cloud host is wrong'
    Assert-True ($actual.Settings.Infrastructure.Redis.ConnectionString.StartsWith('redis:')) 'Actual Redis cloud host is wrong'
    Write-Host 'PASS: actual appsettings cloud configuration is valid (credentials not displayed)'
} finally {
    $resolved = [IO.Path]::GetFullPath($fixture)
    $allowed = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    if (!$resolved.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $resolved) -notmatch '^frame-settings-test-[a-f0-9]{32}$') { throw 'Unsafe fixture path' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
