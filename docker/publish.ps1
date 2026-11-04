#requires -Version 5.1
# 前后端独立发布 仅用户执行此脚本时进行构建与容器更新
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('all', 'backend', 'frontend')]
    [string]$Target = 'all',
    [switch]$Local,
    [string]$Version,
    [string]$Rollback,
    [switch]$FullBackend
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
if (!$Local) {
    $cloudArguments = @{ Target = $Target; Version = $Version; Rollback = $Rollback }
    if ($PSBoundParameters.ContainsKey('FullBackend')) { $cloudArguments.FullBackend = $FullBackend }
    & (Join-Path $PSScriptRoot 'publish-cloud.ps1') @cloudArguments
    exit $LASTEXITCODE
}
if ($Target -eq 'all') { throw '本地模式需要指定 frontend 或 backend' }

<#
<summary>
检查上一条原生命令结果 失败时立即终止发布
</summary>
<param name="Message">失败提示</param>
#>
function Assert-NativeSuccess {
    param([string]$Message)
    if ($LASTEXITCODE -ne 0) { throw $Message }
}

<#
<summary>
读取容器实际发布端口 用于显示地址及检查就绪
</summary>
<param name="Container">容器名称</param>
<param name="Port">容器内部端口</param>
<returns>宿主机 HTTP 地址</returns>
#>
function Get-ContainerAddress {
    param([string]$Container, [int]$Port)
    $bindings = @(& docker port $Container "$Port/tcp")
    Assert-NativeSuccess "无法读取容器 $Container 的发布端口"
    foreach ($binding in $bindings) {
        if ($binding -match '^(?<ip>.*):(?<port>\d+)$') {
            $address = $Matches.ip.Trim('[', ']')
            $publishedPort = $Matches.port
            if ($address -in @('0.0.0.0', '127.0.0.1', '::', '::1')) { $address = 'localhost' }
            elseif ($address.Contains(':')) { $address = "[$address]" }
            return "http://${address}:$publishedPort"
        }
    }
    throw "容器 $Container 没有发布端口 $Port"
}

<#
<summary>
等待后端就绪 避免仅容器启动就报告发布成功
</summary>
<param name="Address">后端宿主机地址</param>
#>
function Wait-BackendReady {
    param([string]$Address)
    Write-Host '正在等待后端就绪'
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt 120) {
        try {
            # 直接访问容器发布端口 兼容 Windows PowerShell 5.1 并绕过系统代理
            $request = [System.Net.WebRequest]::Create("$Address/health/ready")
            $request.Proxy = $null
            $request.Timeout = 3000
            $response = $request.GetResponse()
            try {
                if ([int]$response.StatusCode -eq 200) { return }
            }
            finally { $response.Dispose() }
        }
        catch { Write-Verbose '后端尚未就绪' }
        Start-Sleep -Seconds 2
    }
    throw '后端已更新但尚未就绪，请运行 docker compose logs --tail 100 backend 查看日志'
}

if (!(Get-Command docker -ErrorAction SilentlyContinue)) { throw '需要安装 Docker 命令行工具' }
& docker version --format '{{.Server.Version}}'
Assert-NativeSuccess '请先启动 Docker Desktop'

if ($Target -eq 'backend') {
    & (Join-Path $PSScriptRoot 'configure-nginx.ps1')
    $envPath = Join-Path $PSScriptRoot '.env'
    & docker compose --project-directory $PSScriptRoot --env-file $envPath -f (Join-Path $PSScriptRoot 'compose.yaml') up -d --build backend
    Assert-NativeSuccess '后端构建或容器更新失败'
    $backendAddress = Get-ContainerAddress 'backend' 8080
    Wait-BackendReady $backendAddress
    Write-Host "后端发布成功，健康检查地址：$backendAddress/health/ready"
}
else {
    $webRoot = Join-Path $projectRoot 'web'
    $npmExecutable = if ($env:OS -eq 'Windows_NT') { 'npm.cmd' } else { 'npm' }
    if (!(Get-Command $npmExecutable -ErrorAction SilentlyContinue)) { throw '需要安装 Node.js 和 npm' }
    $previousApiOverride = [Environment]::GetEnvironmentVariable('VITE_API_BASE_URL', 'Process')
    Push-Location $webRoot
    try {
        # 发布构建固定使用同源代理 浏览器不接触 Docker 内部主机名
        $env:VITE_API_BASE_URL = '/api'
        if (!(Test-Path -LiteralPath (Join-Path $webRoot 'node_modules'))) {
            & $npmExecutable ci
            Assert-NativeSuccess '前端依赖安装失败'
        }
        & $npmExecutable run build
        Assert-NativeSuccess '前端构建失败，已保留当前发布页面'
    }
    finally {
        [Environment]::SetEnvironmentVariable('VITE_API_BASE_URL', $previousApiOverride, 'Process')
        Pop-Location
    }
    $dist = Join-Path $webRoot 'dist'
    $index = Join-Path $dist 'index.html'
    if (!(Test-Path -LiteralPath $index)) { throw '前端构建未生成 dist/index.html' }
    & (Join-Path $PSScriptRoot 'configure-nginx.ps1')
    # 先发布资源再切换首页 保留旧哈希资源使已打开的页面仍能加载
    foreach ($entry in Get-ChildItem -LiteralPath $dist -Force | Where-Object Name -ne 'index.html') {
        & docker cp $entry.FullName 'nginx:/usr/share/nginx/html/'
        Assert-NativeSuccess "无法发布前端资源 $($entry.Name)"
    }
    & docker cp $index 'nginx:/usr/share/nginx/html/.frame-index-next.html'
    Assert-NativeSuccess '无法上传新的前端首页'
    & docker exec nginx mv -- '/usr/share/nginx/html/.frame-index-next.html' '/usr/share/nginx/html/index.html'
    Assert-NativeSuccess '无法启用新的前端首页'
    Write-Host '前端发布成功'
}
$frontendAddress = Get-ContainerAddress 'nginx' 80
Write-Host "前端地址：$frontendAddress"
