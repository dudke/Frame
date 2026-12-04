#requires -Version 5.1
# Read deployment metadata separately from the application's local runtime settings.
function Read-DeploymentJson {
    param([Parameter(Mandatory)][string]$Path)
    $json = [IO.File]::ReadAllText($Path)
    $json = [regex]::Replace($json, '"(?:\\.|[^"\\])*"|//[^\r\n]*|/\*[\s\S]*?\*/', [Text.RegularExpressions.MatchEvaluator]{
        param($match)
        if ($match.Value.StartsWith('"')) { return $match.Value }
        return ''
    })
    $settings = $json | ConvertFrom-Json
    $localPath = Join-Path (Split-Path -Parent $Path) 'appsettings.Local.json'
    if ((Split-Path -Leaf $Path) -eq 'appsettings.json' -and (Test-Path -LiteralPath $localPath)) {
        $localSettings = Read-DeploymentJson -Path $localPath
        Merge-LocalDeploymentSettings -Target $settings -Overrides $localSettings
    }
    return $settings
}
function Merge-LocalDeploymentSettings {
    param($Target, $Overrides)
    foreach ($property in $Overrides.PSObject.Properties) {
        $existing = $Target.PSObject.Properties[$property.Name]
        if ($existing -and $existing.Value -is [pscustomobject] -and $property.Value -is [pscustomobject]) {
            Merge-LocalDeploymentSettings -Target $existing.Value -Overrides $property.Value
        } else {
            $Target | Add-Member -NotePropertyName $property.Name -NotePropertyValue $property.Value -Force
        }
    }
}
function Read-FullPublishSetting {
    param([Parameter(Mandatory)][string]$Path)
    $value = (Read-DeploymentJson $Path).Deployment.FullPublish
    if ($null -eq $value) { return $false }
    if ($value -isnot [bool]) { throw 'Deployment.FullPublish 必须为 true 或 false。' }
    return $value
}
function Read-DatabaseSyncSetting {
    param([Parameter(Mandatory)][string]$Path)
    $value = (Read-DeploymentJson $Path).Deployment.SyncDatabase
    if ($null -eq $value) { return $false }
    if ($value -isnot [bool]) { throw 'Deployment.SyncDatabase 必须为 true 或 false。' }
    return $value
}
function Read-DatabaseSyncConnections {
    param([Parameter(Mandatory)][string]$Path)
    $settings = Read-DeploymentJson $Path
    $source = [string]$settings.Deployment.DatabaseSync.SourceConnectionString
    $target = [string]$settings.Deployment.DatabaseSync.TargetConnectionString
    if ([string]::IsNullOrWhiteSpace($source)) { $source = [string]$settings.ConnectionStrings.Default }
    if ([string]::IsNullOrWhiteSpace($target)) { $target = [string]$settings.Deployment.Cloud.ConnectionStrings.Default }
    $connections = @()
    foreach ($value in @($source, $target)) {
        $builder = New-Object System.Data.Common.DbConnectionStringBuilder
        try { $builder.set_ConnectionString($value) } catch { throw '数据库同步连接字符串格式无效。' }
        if (!$builder.ContainsKey('Host') -or !$builder.ContainsKey('Database') -or
            [string]::IsNullOrWhiteSpace([string]$builder['Host']) -or
            [string]::IsNullOrWhiteSpace([string]$builder['Database']) -or
            [string]$builder['Database'] -in @('postgres', 'template0', 'template1') -or
            [Text.Encoding]::UTF8.GetByteCount([string]$builder['Database']) -gt 63) {
            throw '数据库同步来源和目标必须指定主机及有效业务主库，不能使用系统库。'
        }
        $connections += $builder
    }
    return [pscustomobject]@{ Source = $connections[0]; Target = $connections[1] }
}
function Convert-DatabaseSyncConnection {
    param([Parameter(Mandatory)]$Builder)
    $hostName = [string]$Builder.get_Item('Host')
    $port = if ($Builder.ContainsKey('Port')) { [string]$Builder.get_Item('Port') } else { '5432' }
    $user = if ($Builder.ContainsKey('Username')) { [string]$Builder.get_Item('Username') } elseif ($Builder.ContainsKey('User ID')) { [string]$Builder.get_Item('User ID') } else { '' }
    $password = if ($Builder.ContainsKey('Password')) { [string]$Builder.get_Item('Password') } else { '' }
    if ($hostName -notmatch '^[a-zA-Z0-9._-]+$' -or $port -notmatch '^\d{1,5}$' -or [int]$port -lt 1 -or [int]$port -gt 65535 -or !$user -or $user.Contains("`n") -or $password.Contains("`n") -or $user.Contains("`r") -or $password.Contains("`r")) { throw '数据库同步连接的主机、端口或用户无效。' }
    return @{ host=$hostName; port=[int]$port; database=[string]$Builder.get_Item('Database'); user=$user; password=$password }
}
function Read-CloudDeploymentSettings {
    param([Parameter(Mandatory)][string]$Path)
    $settings = Read-DeploymentJson $Path
    if ($settings.Deployment.FullBackend -isnot [bool]) {
        throw 'Deployment.FullBackend 必须为 true（全量）或 false（增量）。'
    }
    $cloud = $settings.Deployment.Cloud
    if (!$cloud -or [string]::IsNullOrWhiteSpace([string]$cloud.ConnectionStrings.Default)) {
        throw '请填写 Deployment.Cloud.ConnectionStrings.Default 云端 PostgreSQL 连接字符串。'
    }
    $connection = New-Object System.Data.Common.DbConnectionStringBuilder
    try { $connection.set_ConnectionString([string]$cloud.ConnectionStrings.Default) }
    catch { throw 'Deployment.Cloud.ConnectionStrings.Default 格式无效，请检查 PostgreSQL 连接字符串。' }
    $catalog = if ($connection.ContainsKey('Database')) { [string]$connection.get_Item('Database') } else { '' }
    if ([string]::IsNullOrWhiteSpace($catalog) -or $catalog -in @('postgres', 'template0', 'template1') -or [Text.Encoding]::UTF8.GetByteCount($catalog) -gt 63) {
        throw '云端 PostgreSQL 必须指定 Frame 等业务主库，不能使用系统库或维护库。'
    }
    $redis = $cloud.Infrastructure.Redis
    if (!$redis -or $redis.Enabled -isnot [bool] -or [string]::IsNullOrWhiteSpace([string]$redis.ConnectionString)) {
        throw '请填写 Deployment.Cloud.Infrastructure.Redis 的 Enabled（布尔值）和 ConnectionString。'
    }
    $fullBackend = $settings.Deployment.FullBackend
    $settings.ConnectionStrings.Default = [string]$cloud.ConnectionStrings.Default
    $settings.Infrastructure.Redis.Enabled = $redis.Enabled
    $settings.Infrastructure.Redis.ConnectionString = [string]$redis.ConnectionString
    if ($cloud.News.Translation.Endpoint -and $settings.News.Translation) {
        $settings.News.Translation.Endpoint = [string]$cloud.News.Translation.Endpoint
    }
    # Do not send the local/cloud alternatives or publishing options to the runtime.
    $settings.PSObject.Properties.Remove('Deployment')
    $settings.Jwt.SigningKey = ''
    $settings.Wechat.AppSecret = ''
    return [pscustomobject]@{ Settings = $settings; FullBackend = $fullBackend; Catalog = $catalog }
}
