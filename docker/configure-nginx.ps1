#requires -Version 5.1
# 复用现有容器 校验并热加载反向代理 仅保留本次失败回滚
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'prepare.ps1')
foreach ($container in @('postgres', 'redis', 'rabbitmq', 'nginx')) {
    $networks = & docker inspect $container --format '{{json .NetworkSettings.Networks}}'
    if ($LASTEXITCODE -ne 0) { throw "无法检查现有容器 $container" }
    $connections = $networks | ConvertFrom-Json
    if (!$connections.PSObject.Properties['app-network']) {
        & docker network connect app-network $container
        if ($LASTEXITCODE -ne 0) { throw "无法将 $container 连接至 app-network" }
    }
}
# 临时回滚副本仅用于本次配置验证 不在项目保存历史备份
$temporary = '/tmp/frame-nginx-' + [guid]::NewGuid().ToString('N') + '.conf'
& docker exec nginx cp /etc/nginx/conf.d/default.conf $temporary
if ($LASTEXITCODE -ne 0) { throw '无法准备 Nginx 回滚文件' }
try {
    & docker cp (Join-Path $PSScriptRoot 'nginx.conf') 'nginx:/etc/nginx/conf.d/default.conf'
    if ($LASTEXITCODE -ne 0) { throw '无法复制 Nginx 配置' }
    & docker exec nginx nginx -t
    if ($LASTEXITCODE -ne 0) { throw 'Nginx 配置校验失败' }
    & docker exec nginx nginx -s reload
    if ($LASTEXITCODE -ne 0) { throw 'Nginx 配置重载失败' }
}
catch {
    & docker exec nginx cp $temporary /etc/nginx/conf.d/default.conf
    & docker exec nginx nginx -s reload
    throw
}
finally { & docker exec nginx rm -f -- $temporary }
# 使用不含内嵌引号的模板 避免 Windows PowerShell 原生命令参数丢失引号
$networkJson = & docker inspect nginx --format '{{json .NetworkSettings.Networks}}'
if ($LASTEXITCODE -ne 0) { throw '无法检查 Nginx 代理网络' }
$proxyNetworks = $networkJson | ConvertFrom-Json
$proxyAddress = [string]$proxyNetworks.'app-network'.IPAddress
if ($proxyAddress -notmatch '^\d{1,3}(\.\d{1,3}){3}$') { throw '无法确定 Nginx 代理 IP' }
$envPath = Join-Path $PSScriptRoot '.env'
$content = [IO.File]::ReadAllText($envPath)
$line = "FRAME_NGINX_PROXY='$proxyAddress'"
if ($content -match '(?m)^FRAME_NGINX_PROXY=.*$') { $content = [regex]::Replace($content, '(?m)^FRAME_NGINX_PROXY=.*$', $line) }
else { $content += [Environment]::NewLine + $line + [Environment]::NewLine }
[IO.File]::WriteAllText($envPath, $content, [Text.UTF8Encoding]::new($false))
Write-Host '现有 Nginx 已配置，后端由 docker compose 单独管理'
