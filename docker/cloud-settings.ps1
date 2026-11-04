#requires -Version 5.1
# Read deployment metadata separately from the application's local runtime settings.
function Read-CloudDeploymentSettings {
    param([Parameter(Mandatory)][string]$Path)
    $json = [IO.File]::ReadAllText($Path)
    $json = [regex]::Replace($json, '"(?:\\.|[^"\\])*"|//[^\r\n]*|/\*[\s\S]*?\*/', [Text.RegularExpressions.MatchEvaluator]{
        param($match)
        if ($match.Value.StartsWith('"')) { return $match.Value }
        return ''
    })
    $settings = $json | ConvertFrom-Json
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
    # Do not send the local/cloud alternatives or publishing options to the runtime.
    $settings.PSObject.Properties.Remove('Deployment')
    $settings.Jwt.SigningKey = ''
    $settings.Wechat.AppSecret = ''
    return [pscustomobject]@{ Settings = $settings; FullBackend = $fullBackend; Catalog = $catalog }
}
