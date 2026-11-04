#requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('all', 'frontend', 'backend')][string]$Target = 'all',
    [string]$Version,
    [string]$Rollback,
    [switch]$FullBackend
)
$ErrorActionPreference = 'Stop'
$OutputEncoding = [Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = $OutputEncoding
$env:DOTNET_CLI_UI_LANGUAGE = 'zh-Hans'
$startedAt = Get-Date
$totalWatch = [Diagnostics.Stopwatch]::StartNew()
Write-Host "[提示] 发布开始：$($startedAt.ToString('yyyy-MM-dd HH:mm:ss zzz'))"
$projectRoot = Split-Path -Parent $PSScriptRoot
$server = 'root@8.134.213.31'
$connectionOptions = @('-o', 'BatchMode=yes', '-o', 'ConnectTimeout=10', '-o', 'ServerAliveInterval=15', '-o', 'ServerAliveCountMax=2', '-o', 'ClearAllForwardings=yes')
$sshOptions = @('-n', '-T') + $connectionOptions
function Invoke-Checked {
    param([string]$Command, [string[]]$Arguments)
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command 执行失败（退出码 $LASTEXITCODE），请查看上方原始日志。" }
}
try {
    if ($Rollback) {
        if ($Rollback -notmatch '^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,63}$') { throw '回滚版本号无效' }
        Write-Host "[提示] 正在回滚版本：$Rollback"
        Invoke-Checked ssh ($sshOptions + @($server, "python3 /opt/frame/releases/$Rollback/deploy-cloud.py rollback $Rollback"))
        exit 0
    }
    if ($Target -in @('all', 'backend')) {
        . (Join-Path $PSScriptRoot 'cloud-settings.ps1')
        $deployment = Read-CloudDeploymentSettings -Path (Join-Path $projectRoot 'api/appsettings.json')
        $settings = $deployment.Settings
        if (!$PSBoundParameters.ContainsKey('FullBackend')) { $FullBackend = [switch]$deployment.FullBackend }
        Write-Host ('[提示] 已读取 appsettings.json 云端连接配置；后端打包模式：{0}。' -f $(if ($FullBackend) { '全量' } else { '增量' }))
        if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) { throw '发布后端需要安装 .NET 10 SDK，无需本机 Docker。' }
        # The server-side probe only lists runtimes in an isolated, network-free container.
        # This one command intentionally receives Python source on stdin; all others use -n.
        Write-Host '[提示] 正在检查服务器缓存的 .NET 运行时。'
        Get-Content -LiteralPath (Join-Path $PSScriptRoot 'deploy-cloud.py') -Raw -Encoding UTF8 | & ssh @connectionOptions -T $server 'python3 - preflight'
        if ($LASTEXITCODE -ne 0) { throw '服务器没有兼容的 ASP.NET Core 10 缓存运行时，未下载镜像或修改服务。' }
    }
    if (!$Version) { $Version = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8) }
    if ($Version -notmatch '^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,63}$') { throw '发布版本号无效' }
    $stage = Join-Path $projectRoot ".validation/cloud-$Version"
    if (Test-Path -LiteralPath $stage) { throw '本地已存在此发布版本，请使用新的版本号' }
    New-Item -ItemType Directory -Path $stage | Out-Null
    # Fail before building if the existing infrastructure is incompatible.
    Write-Host '[提示] 正在检查服务器基础服务和容器网络。'
    Invoke-Checked ssh ($sshOptions + @($server, 'test -f /opt/frame/.env && docker network inspect frame_frame-network >/dev/null && docker inspect postgres redis rabbitmq nginx >/dev/null'))
    $buildTimes=@{}
    $buildScript=Join-Path $PSScriptRoot 'build-cloud-release.ps1'
    if($Target -eq 'all'){
        Write-Host '[提示] 前端与后端正在并行构建；两边均校验成功后才统一上传和启用。'
        $jobs=@()
        try {
            foreach($part in @('frontend','backend')){
                $jobs+=Start-Job -ScriptBlock {
                    param($scriptPath,$buildTarget,$buildStage,$buildServer,$full)
                    $ErrorActionPreference='Stop'
                    & $scriptPath -Target $buildTarget -Stage $buildStage -Server $buildServer -FullBackend:$full
                } -ArgumentList @($buildScript,$part,$stage,$server,([bool]$FullBackend))
            }
            do {
                $running=@($jobs | Where-Object {$_.State -in @('Running','NotStarted')})
                if($running.Count){Wait-Job -Job $running -Any -Timeout 1 | Out-Null}
                foreach($job in $jobs){
                    Receive-Job -Job $job -ErrorAction Continue | ForEach-Object {
                        if($_.ReleaseBuild){$buildTimes[[string]$_.ReleaseBuild]=[double]$_.Seconds}else{Write-Output $_}
                    }
                }
                if($jobs | Where-Object {$_.State -in @('Failed','Stopped')}){throw '有构建任务失败，整次发布已停止，未上传或启用新版本。'}
            } while(@($jobs | Where-Object {$_.State -in @('Running','NotStarted')}).Count)
            if($buildTimes.Count -ne 2){throw '构建结果不完整，已停止发布'}
        } finally {
            foreach($job in $jobs){if($job.State -in @('Running','NotStarted')){Stop-Job -Job $job};Remove-Job -Job $job -Force}
        }
    } else {
        & $buildScript -Target $Target -Stage $stage -Server $server -FullBackend:$FullBackend | ForEach-Object {
            if($_.ReleaseBuild){$buildTimes[[string]$_.ReleaseBuild]=[double]$_.Seconds}else{Write-Output $_}
        }
        if(!$buildTimes.ContainsKey($Target)){throw '构建结果不完整，已停止发布'}
    }
    Copy-Item (Join-Path $PSScriptRoot 'deploy-cloud.py') $stage
    Copy-Item (Join-Path $PSScriptRoot 'nginx.conf') $stage
    $manifest = @{}
    Get-ChildItem -LiteralPath $stage -File | ForEach-Object { $manifest[$_.Name] = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }
    [IO.File]::WriteAllText((Join-Path $stage 'checksums.json'), ($manifest | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
    $uploadWatch = [Diagnostics.Stopwatch]::StartNew()
    Write-Host '[提示] 正在准备服务器目录并上传发布文件。'
    Invoke-Checked ssh ($sshOptions + @($server, "mkdir -p /opt/frame/releases && mkdir /opt/frame/releases/$Version"))
    foreach ($file in Get-ChildItem -LiteralPath $stage -File) {
        Write-Host "[上传] $($file.Name)（$($file.Length) 字节）"
        Invoke-Checked scp (@('-B') + $connectionOptions + @($file.FullName, "${server}:/opt/frame/releases/$Version/$($file.Name)"))
    }
    $uploadWatch.Stop()
    Write-Host ('[完成] 上传成功，耗时 {0:N1} 秒' -f $uploadWatch.Elapsed.TotalSeconds)
    $activationWatch = [Diagnostics.Stopwatch]::StartNew()
    Write-Host '[提示] 正在校验上传文件、更新服务并执行健康检查。'
    Invoke-Checked ssh ($sshOptions + @($server, "python3 /opt/frame/releases/$Version/deploy-cloud.py $Target $Version"))
    $activationWatch.Stop()
    $totalWatch.Stop()
    Write-Host ('[完成] 服务更新及健康检查通过，耗时 {0:N1} 秒' -f $activationWatch.Elapsed.TotalSeconds)
    Write-Host "[完成] 发布成功！版本：$Version"
    Write-Host "开始时间：$($startedAt.ToString('yyyy-MM-dd HH:mm:ss zzz'))"
    Write-Host "结束时间：$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')"
    if ($buildTimes.ContainsKey('frontend')) { Write-Host ('前端构建和打包耗时：{0:N1} 秒' -f $buildTimes.frontend) }
    if ($buildTimes.ContainsKey('backend')) { Write-Host ('后端构建和打包耗时：{0:N1} 秒' -f $buildTimes.backend) }
    Write-Host ('上传耗时：{0:N1} 秒' -f $uploadWatch.Elapsed.TotalSeconds)
    Write-Host ('发布总耗时：{0:N1} 秒' -f $totalWatch.Elapsed.TotalSeconds)
    Write-Host '前端地址：http://8.134.213.31/'
    Write-Host '后端接口前缀：http://8.134.213.31/api（接口基础路径）'
    Write-Host '后端健康检查：http://8.134.213.31/health/ready'
    if ($Target -in @('all', 'backend') -and $settings.Swagger.Enabled) {
        Write-Host '接口文档地址：http://8.134.213.31/swagger/'
    }
    exit 0
} catch {
    Write-Host ('[失败] 发布未完成，已耗时 {0:N1} 秒。请查看上方日志。' -f $totalWatch.Elapsed.TotalSeconds)
    Write-Error $_
    exit 1
}
