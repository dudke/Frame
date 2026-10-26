#requires -Version 5.1
# 前后端独立发布 仅用户执行此脚本时进行构建与容器更新
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('all', 'backend', 'frontend')]
    [string]$Target = 'all',
    [switch]$Local,
    [string]$Version,
    [string]$Rollback
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
if (!$Local) {
    & (Join-Path $PSScriptRoot 'publish-cloud.ps1') -Target $Target -Version $Version -Rollback $Rollback
    exit $LASTEXITCODE
}
if ($Target -eq 'all') { throw 'Local mode requires frontend or backend' }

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
    Assert-NativeSuccess "Cannot read the published port of $Container"
    foreach ($binding in $bindings) {
        if ($binding -match '^(?<ip>.*):(?<port>\d+)$') {
            $address = $Matches.ip.Trim('[', ']')
            $publishedPort = $Matches.port
            if ($address -in @('0.0.0.0', '127.0.0.1', '::', '::1')) { $address = 'localhost' }
            elseif ($address.Contains(':')) { $address = "[$address]" }
            return "http://${address}:$publishedPort"
        }
    }
    throw "Container $Container has no published port $Port"
}

<#
<summary>
等待后端就绪 避免仅容器启动就报告发布成功
</summary>
<param name="Address">后端宿主机地址</param>
#>
function Wait-BackendReady {
    param([string]$Address)
    Write-Host 'Waiting for backend readiness'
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
        catch { Write-Verbose 'Backend is not ready yet' }
        Start-Sleep -Seconds 2
    }
    throw 'Backend was updated but is not ready Check docker compose logs --tail 100 backend'
}

if (!(Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Docker CLI is required' }
& docker version --format '{{.Server.Version}}'
Assert-NativeSuccess 'Docker Desktop must be running'

if ($Target -eq 'backend') {
    & (Join-Path $PSScriptRoot 'configure-nginx.ps1')
    $envPath = Join-Path $PSScriptRoot '.env'
    if ([IO.File]::ReadAllText($envPath) -match '(?m)^FRAME_DATABASE_CONNECTION=.*CHANGE_ME') {
        throw 'Fill the local credentials in .env before publishing'
    }
    & docker compose --project-directory $PSScriptRoot --env-file $envPath -f (Join-Path $PSScriptRoot 'compose.yaml') up -d --build backend
    Assert-NativeSuccess 'Backend build or container update failed'
    $backendAddress = Get-ContainerAddress 'backend' 8080
    Wait-BackendReady $backendAddress
    Write-Host "Backend published $backendAddress/health/ready"
}
else {
    $webRoot = Join-Path $projectRoot 'web'
    $npmExecutable = if ($env:OS -eq 'Windows_NT') { 'npm.cmd' } else { 'npm' }
    if (!(Get-Command $npmExecutable -ErrorAction SilentlyContinue)) { throw 'Node.js and npm are required' }
    $previousApiOverride = [Environment]::GetEnvironmentVariable('VITE_API_BASE_URL', 'Process')
    Push-Location $webRoot
    try {
        # 发布构建固定使用同源代理 浏览器不接触 Docker 内部主机名
        $env:VITE_API_BASE_URL = '/api'
        if (!(Test-Path -LiteralPath (Join-Path $webRoot 'node_modules'))) {
            & $npmExecutable ci
            Assert-NativeSuccess 'Frontend dependency installation failed'
        }
        & $npmExecutable run build
        Assert-NativeSuccess 'Frontend build failed Existing published pages were preserved'
    }
    finally {
        [Environment]::SetEnvironmentVariable('VITE_API_BASE_URL', $previousApiOverride, 'Process')
        Pop-Location
    }
    $dist = Join-Path $webRoot 'dist'
    $index = Join-Path $dist 'index.html'
    if (!(Test-Path -LiteralPath $index)) { throw 'Frontend build did not produce dist/index.html' }
    & (Join-Path $PSScriptRoot 'configure-nginx.ps1')
    # 先发布资源再切换首页 保留旧哈希资源使已打开的页面仍能加载
    foreach ($entry in Get-ChildItem -LiteralPath $dist -Force | Where-Object Name -ne 'index.html') {
        & docker cp $entry.FullName 'nginx:/usr/share/nginx/html/'
        Assert-NativeSuccess "Cannot publish frontend resource $($entry.Name)"
    }
    & docker cp $index 'nginx:/usr/share/nginx/html/.frame-index-next.html'
    Assert-NativeSuccess 'Cannot upload the new frontend index'
    & docker exec nginx mv -- '/usr/share/nginx/html/.frame-index-next.html' '/usr/share/nginx/html/index.html'
    Assert-NativeSuccess 'Cannot activate the new frontend index'
    Write-Host 'Frontend published'
}
$frontendAddress = Get-ContainerAddress 'nginx' 80
Write-Host "Open $frontendAddress to check the application"
