#requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('all', 'frontend', 'backend')][string]$Target = 'all',
    [string]$Version,
    [string]$Rollback,
    [switch]$FullBackend
)
$ErrorActionPreference = 'Stop'
function Get-Sha256Hex([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($sha.ComputeHash($stream))).Replace('-', '').ToLowerInvariant() }
    finally { $sha.Dispose(); $stream.Dispose() }
}
$OutputEncoding = [Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = $OutputEncoding
$env:DOTNET_CLI_UI_LANGUAGE = 'zh-Hans'
$startedAt = Get-Date
$totalWatch = [Diagnostics.Stopwatch]::StartNew()
Write-Host "[提示] 发布开始：$($startedAt.ToString('yyyy-MM-dd HH:mm:ss zzz'))"
$projectRoot = Split-Path -Parent $PSScriptRoot
$stage = $null
$server = $env:FRAME_DEPLOY_SERVER
if ([string]::IsNullOrWhiteSpace($server)) {
    . (Join-Path $PSScriptRoot 'cloud-settings.ps1')
    $server = [string](Read-DeploymentJson -Path (Join-Path $projectRoot 'api/appsettings.json')).Deployment.Server
}
if ([string]::IsNullOrWhiteSpace($server) -or $server.StartsWith('-') -or $server -notmatch '^[a-zA-Z0-9_.@:-]+$') { throw '请在 api/appsettings.Local.json 中设置 Deployment.Server，或设置 FRAME_DEPLOY_SERVER（user@host）。' }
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
    . (Join-Path $PSScriptRoot 'cloud-settings.ps1')
    $fullPublish = Read-FullPublishSetting -Path (Join-Path $projectRoot 'api/appsettings.json')
    $syncDatabase = Read-DatabaseSyncSetting -Path (Join-Path $projectRoot 'api/appsettings.json')
    if ($syncDatabase) {
        if ($Target -notin @('all','backend')) { throw '数据库同步仅支持完整发布或后端发布。' }
        $syncConnections = Read-DatabaseSyncConnections -Path (Join-Path $projectRoot 'api/appsettings.json')
        $syncSource = Convert-DatabaseSyncConnection $syncConnections.Source
        $syncTarget = Convert-DatabaseSyncConnection $syncConnections.Target
        if ($syncSource.host -eq '127.0.0.1' -and $syncSource.port -eq 15432 -and $syncTarget.host -eq '127.0.0.1' -and $syncTarget.port -eq 5432) {
            throw '当前连接配置用于从云端拉取到本机。请关闭 Deployment.SyncDatabase，并使用 docker/pull-database.ps1。'
        }
        if ($syncSource.database -cne $syncTarget.database) { throw '数据库同步来源和目标的主库名必须一致，以保持组织库引用有效。' }
        $tunnelPort = Get-Random -Minimum 30000 -Maximum 60000
    }
    if ($Target -in @('all', 'backend')) {
        . (Join-Path $PSScriptRoot 'cloud-settings.ps1')
        $deployment = Read-CloudDeploymentSettings -Path (Join-Path $projectRoot 'api/appsettings.json')
        $settings = $deployment.Settings
        if (!$PSBoundParameters.ContainsKey('FullBackend')) { $FullBackend = [switch]$deployment.FullBackend }
        if ($fullPublish) { $FullBackend = $true }
        Write-Host ('[提示] 已读取 appsettings.json 云端连接配置；后端打包模式：{0}。' -f $(if ($FullBackend) { '全量' } else { '增量' }))
        if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) { throw '发布后端需要安装 .NET 10 SDK，无需本机 Docker。' }
    }
    if (!$Version) { $Version = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8) }
    if ($Version -notmatch '^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,63}$') { throw '发布版本号无效' }
    $stage = Join-Path ([IO.Path]::GetTempPath()) ('frame-deploy-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stage -ErrorAction Stop | Out-Null
    $buildTimes=@{}
    $buildScript=Join-Path $PSScriptRoot 'build-cloud-release.ps1'
    Copy-Item (Join-Path $PSScriptRoot 'deploy-cloud.py') $stage
    Copy-Item (Join-Path $PSScriptRoot 'database-sync.py') $stage
    Copy-Item (Join-Path $PSScriptRoot 'nginx.conf') $stage
    Write-Host '[提示] 正在并行检查服务器并构建发布包；检查通过后完成的包立即上传。'
        $jobs=@()
        $uploadJobs=@()
        $pendingUploads=[Collections.Generic.Queue[object]]::new()
        $queuedParts=@{}
        $manifestQueued=$false
        $uploadWatch=$null
        $lastUploadNotice=0
        try {
            $jobs += Start-Job -Name 'server-check' -ScriptBlock {
                param($dockerRoot, $hostName, $options, $checkRuntime, $releaseVersion)
                # Native stderr can contain warnings; use exit status as the failure signal.
                $ErrorActionPreference = 'Continue'
                Write-Host '[提示] 正在检查服务器基础服务、网络和运行时并准备发布目录。'
                $remoteCommand = 'test -f /opt/frame/.env && docker network inspect frame_frame-network >/dev/null && docker inspect postgres redis rabbitmq nginx >/dev/null'
                if ($checkRuntime) {
                    $remoteCommand += ' && python3 - preflight'
                } else {
                    $remoteCommand += ' && python3 - preflight-frontend'
                }
                $remoteCommand += " && mkdir -p /opt/frame/releases && mkdir /opt/frame/releases/$releaseVersion"
                Get-Content -LiteralPath (Join-Path $dockerRoot 'deploy-cloud.py') -Raw -Encoding UTF8 | & ssh @options -T $hostName $remoteCommand
                if ($LASTEXITCODE -ne 0) { throw '服务器检查或发布目录准备失败。' }
                [pscustomobject]@{ ServerCheck = $true }
            } -ArgumentList @($PSScriptRoot,$server,$connectionOptions,($Target -in @('all','backend')),$Version)
            $parts = if ($Target -eq 'all') { @('frontend','backend') } else { @($Target) }
            foreach($part in $parts){
                $jobs+=Start-Job -Name "build-$part" -ScriptBlock {
                    param($scriptPath,$buildTarget,$buildStage,$buildServer,$full,$fullWeb)
                    $ErrorActionPreference='Stop'
                    & $scriptPath -Target $buildTarget -Stage $buildStage -Server $buildServer -FullBackend:$full -FullFrontend:$fullWeb
                } -ArgumentList @($buildScript,$part,$stage,$server,([bool]$FullBackend),([bool]$fullPublish))
            }
            $serverChecked = $false
            $staticQueued = $false
            $idlePasses = 0
            do {
                foreach($job in @($jobs) + @($uploadJobs)){
                    Receive-Job -Job $job -ErrorAction Continue | ForEach-Object {
                        if($_.ReleaseBuild){$buildTimes[[string]$_.ReleaseBuild]=[double]$_.Seconds}
                        elseif ($_.ServerCheck) { $serverChecked = $true }
                        else{Write-Output $_}
                    }
                }
                if(@($jobs) + @($uploadJobs) | Where-Object {$_.State -in @('Failed','Stopped')}){throw '服务器检查、构建或上传失败，整次发布已停止，未启用新版本。'}
                $checkComplete = $serverChecked -and ($jobs | Where-Object { $_.Name -eq 'server-check' }).State -eq 'Completed'
                if ($checkComplete -and !$staticQueued) {
                    $pendingUploads.Enqueue(@((Join-Path $stage 'deploy-cloud.py'), (Join-Path $stage 'database-sync.py'), (Join-Path $stage 'nginx.conf')))
                    $staticQueued = $true
                }
                foreach ($part in $parts) {
                    $buildJob = $jobs | Where-Object { $_.Name -eq "build-$part" }
                    if ($checkComplete -and !$queuedParts.ContainsKey($part) -and $buildJob.State -eq 'Completed' -and $buildTimes.ContainsKey($part)) {
                        $names = if ($part -eq 'frontend') { @('web.tar.gz','frontend-files.json') } else { @('backend-files.json','backend-target.json','backend.tar.gz','Dockerfile','appsettings.json') }
                        $paths = @($names | ForEach-Object { Join-Path $stage $_ })
                        foreach ($path in $paths) { if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "发布产物缺失：$path" } }
                        $pendingUploads.Enqueue($paths)
                        $queuedParts[$part] = $true
                    }
                }
                if ($checkComplete -and !$manifestQueued -and $queuedParts.Count -eq $parts.Count) {
                    $manifest = @{}
                    Get-ChildItem -LiteralPath $stage -File | ForEach-Object { $manifest[$_.Name] = (Get-Sha256Hex $_.FullName) }
                    [IO.File]::WriteAllText((Join-Path $stage 'checksums.json'), ($manifest | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
                    # Append the small manifest to the final pending group, avoiding another SSH connection.
                    $waiting = @($pendingUploads.ToArray())
                    $pendingUploads.Clear()
                    for ($index = 0; $index -lt $waiting.Count; $index++) {
                        $files = [string[]]$waiting[$index]
                        if ($index -eq $waiting.Count - 1) { $files += (Join-Path $stage 'checksums.json') }
                        $pendingUploads.Enqueue($files)
                    }
                    if (!$waiting.Count) { $pendingUploads.Enqueue(@((Join-Path $stage 'checksums.json'))) }
                    $manifestQueued = $true
                }
                while ($pendingUploads.Count -gt 0 -and @($uploadJobs | Where-Object { $_.State -in @('Running','NotStarted') }).Count -lt 2) {
                    $paths = [string[]]$pendingUploads.Dequeue()
                    if (!$uploadWatch) { $uploadWatch = [Diagnostics.Stopwatch]::StartNew() }
                    $fileNames = @($paths | ForEach-Object { [IO.Path]::GetFileName($_) }) -join '、'
                    $bytes = ($paths | ForEach-Object { (Get-Item -LiteralPath $_).Length } | Measure-Object -Sum).Sum
                    Write-Host ('[上传中] {0}（共 {1:N2} MB）' -f $fileNames, ($bytes / 1MB))
                    $uploadJobs += Start-Job -ScriptBlock {
                        param($files, $options, $destination, $names)
                        $ErrorActionPreference = 'Continue'
                        for ($attempt = 1; $attempt -le 3; $attempt++) {
                            & scp -B @options @files $destination
                            $code = $LASTEXITCODE
                            if ($code -eq 0) { break }
                            if ($code -ne 255 -or $attempt -eq 3) { throw "SCP 上传失败：$names（退出码 $code，第 $attempt 次尝试）" }
                            Write-Host "[提示] 上传连接中断，3 秒后重试（第 $($attempt + 1)/3 次）：$names"
                            Start-Sleep -Seconds 3
                        }
                        Write-Host "[上传完成] $names"
                    } -ArgumentList @($paths, $connectionOptions, "${server}:/opt/frame/releases/$Version/", $fileNames)
                }
                $activeUploads = @($uploadJobs | Where-Object { $_.State -in @('Running','NotStarted') })
                if ($activeUploads.Count -and $uploadWatch.Elapsed.TotalSeconds - $lastUploadNotice -ge 10) {
                    $lastUploadNotice = $uploadWatch.Elapsed.TotalSeconds
                    Write-Host ('[上传中] 正在上传 {0} 组文件，上传阶段已持续 {1:N0} 秒。' -f $activeUploads.Count, $lastUploadNotice)
                }
                $running=@(@($jobs) + @($uploadJobs) | Where-Object {$_.State -in @('Running','NotStarted')})
                # A job may finish immediately after its last Receive-Job call.
                # Drain completed jobs once more before treating a missing result as failure.
                if (!$running.Count -and !$pendingUploads.Count -and !$manifestQueued) {
                    if (++$idlePasses -gt 1) { throw '服务器检查或构建结果不完整，已停止发布。' }
                } else { $idlePasses = 0 }
                if($running.Count){Wait-Job -Job $running -Any -Timeout 1 | Out-Null}
            } while ($running.Count -or $pendingUploads.Count -or !$manifestQueued)
            foreach ($job in $jobs) {
                Receive-Job -Job $job -ErrorAction Continue | ForEach-Object {
                    if ($_.ReleaseBuild) { $buildTimes[[string]$_.ReleaseBuild] = [double]$_.Seconds }
                    elseif ($_.ServerCheck) { $serverChecked = $true }
                    else { Write-Output $_ }
                }
            }
            foreach ($job in $uploadJobs) { Receive-Job -Job $job -ErrorAction Continue }
            if (@($jobs) + @($uploadJobs) | Where-Object { $_.State -in @('Failed','Stopped') }) { throw '服务器检查、构建或上传失败，整次发布已停止，未启用新版本。' }
            if(!$serverChecked -or $buildTimes.Count -ne $parts.Count){throw '服务器检查或构建结果不完整，已停止发布'}
        } finally {
            foreach($job in @($jobs) + @($uploadJobs)){if($job.State -in @('Running','NotStarted')){Stop-Job -Job $job};Remove-Job -Job $job -Force}
        }
    $uploadWatch.Stop()
    Write-Host ('[完成] 上传成功，上传区间 {0:N1} 秒（包含与构建并行的时间）' -f $uploadWatch.Elapsed.TotalSeconds)
    $activationWatch = [Diagnostics.Stopwatch]::StartNew()
    Write-Host '[提示] 正在校验上传文件、更新服务并执行健康检查。'
    if ($syncDatabase) {
        Write-Host '[提示] 正在同步本机数据库；请确保本机应用已停止写入。云端旧库将保留为备份。'
        $payload = @{ source=$syncSource; target=$syncTarget; tunnel_port=$tunnelPort } | ConvertTo-Json -Compress
        $forward = "127.0.0.1:${tunnelPort}:$($syncSource.host):$($syncSource.port)"
        # ClearAllForwardings=yes also removes an explicitly supplied -R.
        # A database copy runs much longer than a normal SSH command.
        $tunnelOptions = @('-o', 'BatchMode=yes', '-o', 'ConnectTimeout=10',
            '-o', 'ServerAliveInterval=15', '-o', 'ServerAliveCountMax=8', '-o', 'ClearAllForwardings=no')
        $payload | & ssh @tunnelOptions -o ExitOnForwardFailure=yes -R $forward -T $server "python3 /opt/frame/releases/$Version/deploy-cloud.py $Target $Version sync-database"
        if ($LASTEXITCODE -ne 0) { throw "数据库同步或发布失败（退出码 $LASTEXITCODE）。" }
    } else {
        Invoke-Checked ssh ($sshOptions + @($server, "python3 /opt/frame/releases/$Version/deploy-cloud.py $Target $Version"))
    }
    $activationWatch.Stop()
    $totalWatch.Stop()
    Write-Host ('[完成] 服务更新及健康检查通过，耗时 {0:N1} 秒' -f $activationWatch.Elapsed.TotalSeconds)
    Write-Host "[完成] 发布成功！版本：$Version"
    Write-Host "开始时间：$($startedAt.ToString('yyyy-MM-dd HH:mm:ss zzz'))"
    Write-Host "结束时间：$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')"
    if ($buildTimes.ContainsKey('frontend')) { Write-Host ('前端构建和打包耗时：{0:N1} 秒' -f $buildTimes.frontend) }
    if ($buildTimes.ContainsKey('backend')) { Write-Host ('后端构建和打包耗时：{0:N1} 秒' -f $buildTimes.backend) }
    Write-Host ('上传区间（包含等待构建）：{0:N1} 秒' -f $uploadWatch.Elapsed.TotalSeconds)
    Write-Host ('发布总耗时：{0:N1} 秒' -f $totalWatch.Elapsed.TotalSeconds)
    Write-Host '发布完成，请通过所配置的公开域名访问前端、/api 和 /health/ready。'
    if ($Target -in @('all', 'backend') -and $settings.Swagger.Enabled) {
        Write-Host '接口文档路径：/swagger/'
    }
    exit 0
} catch {
    Write-Host ('[失败] 发布未完成，已耗时 {0:N1} 秒。请查看上方日志。' -f $totalWatch.Elapsed.TotalSeconds)
    Write-Host ($_ | Out-String)
    exit 1
} finally {
    if ($stage -and (Test-Path -LiteralPath $stage)) {
        $resolvedStage = [IO.Path]::GetFullPath($stage)
        $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
        if ($resolvedStage.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase) -and
            (Split-Path -Leaf $resolvedStage) -match '^frame-deploy-[a-f0-9]{32}$') {
            Remove-Item -LiteralPath $resolvedStage -Recurse -Force -ErrorAction Continue
        }
    }
}
