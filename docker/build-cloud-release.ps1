#requires -Version 5.1
# 只构建和校验独立产物；上传及启用统一由 publish-cloud.ps1 执行。
[CmdletBinding()]
param([Parameter(Mandatory)][ValidateSet('frontend','backend')][string]$Target,[Parameter(Mandatory)][string]$Stage,[Parameter(Mandatory)][string]$Server,[switch]$FullBackend,[switch]$FullFrontend)
$ErrorActionPreference='Stop'
function Get-Sha256Hex([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($sha.ComputeHash($stream))).Replace('-', '').ToLowerInvariant() }
    finally { $sha.Dispose(); $stream.Dispose() }
}
$env:DOTNET_CLI_UI_LANGUAGE='zh-Hans'
$projectRoot=Split-Path -Parent $PSScriptRoot
$expectedRoot=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar)+[IO.Path]::DirectorySeparatorChar
$stage=[IO.Path]::GetFullPath($Stage)
if(!$stage.StartsWith($expectedRoot,[StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $stage) -notmatch '^frame-deploy-[a-f0-9]{32}$' -or !(Test-Path -LiteralPath $stage -PathType Container)){throw '无效的独立构建目录'}
$server=$Server
$connectionOptions=@('-o','BatchMode=yes','-o','ConnectTimeout=10','-o','ServerAliveInterval=15','-o','ServerAliveCountMax=2','-o','ClearAllForwardings=yes')
function Invoke-Checked {
    param([string]$Command,[string[]]$Arguments)
    # Windows PowerShell 5.1 can turn native stderr warnings into terminating
    # errors when the caller uses Stop. Preserve the output and check the exit code.
    $ErrorActionPreference = 'Continue'
    & $Command @Arguments 2>&1 | ForEach-Object {
        if ($_ -is [System.Management.Automation.ErrorRecord]) { Write-Host $_.ToString() }
        else { Write-Output $_ }
    }
    if ($LASTEXITCODE -ne 0) { throw "$Command 执行失败（退出码 $LASTEXITCODE）" }
}
function Invoke-ParallelTasks {
    param([object[]]$Tasks)
    $jobs = @()
    $results = @{}
    try {
        foreach ($task in $Tasks) {
            $jobs += Start-Job -Name $task.Name -ScriptBlock {
                param($item)
                $ErrorActionPreference = 'Continue'
                $lines = [Collections.Generic.List[string]]::new()
                if ($item.WorkingDirectory) { Set-Location -LiteralPath $item.WorkingDirectory }
                if ($item.Name -in @('inventory','frontend-inventory')) {
                    [string[]]$options = $item.Options
                    $remoteAction = if ($item.Name -eq 'inventory') { 'backend-inventory' } else { 'frontend-inventory' }
                    Get-Content -LiteralPath $item.Source -Raw -Encoding UTF8 | & ssh @options -T $item.Server "python3 - $remoteAction" 2>&1 | ForEach-Object {
                        if ($_ -is [System.Management.Automation.ErrorRecord]) { Write-Host $_.ToString() }
                        else { $lines.Add([string]$_) }
                    }
                } else {
                    [string[]]$arguments = $item.Arguments
                    & $item.Command @arguments 2>&1 | ForEach-Object { Write-Host $_.ToString() }
                }
                if ($LASTEXITCODE -ne 0) { throw "$($item.Name) 执行失败（退出码 $LASTEXITCODE）" }
                [pscustomobject]@{ ParallelTask = $item.Name; Lines = $lines.ToArray() }
            } -ArgumentList @($task)
        }
        do {
            foreach ($job in $jobs) {
                Receive-Job -Job $job -ErrorAction Continue | ForEach-Object {
                    if ($_.ParallelTask) { $results[[string]$_.ParallelTask] = $_ }
                    else { Write-Host $_ }
                }
            }
            if ($jobs | Where-Object { $_.State -in @('Failed','Stopped') }) { throw '并行构建或增量基准读取失败。' }
            $running = @($jobs | Where-Object { $_.State -in @('Running','NotStarted') })
            if ($running.Count) { Wait-Job -Job $running -Any -Timeout 1 | Out-Null }
        } while ($running.Count)
        foreach ($job in $jobs) {
            Receive-Job -Job $job -ErrorAction Continue | ForEach-Object {
                if ($_.ParallelTask) { $results[[string]$_.ParallelTask] = $_ } else { Write-Host $_ }
            }
        }
        if (($jobs | Where-Object { $_.State -ne 'Completed' }) -or $results.Count -ne $Tasks.Count) { throw '并行构建或增量基准读取结果不完整。' }
        return $results
    } finally {
        foreach ($job in $jobs) { if ($job.State -in @('Running','NotStarted')) { Stop-Job -Job $job }; Remove-Job -Job $job -Force }
    }
}
if($Target -eq 'backend'){. (Join-Path $PSScriptRoot 'cloud-settings.ps1');$deployment=Read-CloudDeploymentSettings -Path (Join-Path $projectRoot 'api/appsettings.json');$settings=$deployment.Settings}
    if ($Target -in @('all', 'frontend')) {
        $frontendWatch = [Diagnostics.Stopwatch]::StartNew()
        Write-Host '[提示] 正在检查前端类型、构建 Vue 并打包。'
        $oldApi = $env:VITE_API_BASE_URL
        $webRoot = Join-Path $projectRoot 'web'
        # Build and package the same release-specific directory using absolute paths.
        # This also prevents a separate local build/cleanup from replacing this release's dist.
        $dist = Join-Path $stage 'web-dist'
        Push-Location $webRoot
        try {
            $env:VITE_API_BASE_URL = '/api'
            if (!(Test-Path -LiteralPath (Join-Path $webRoot 'node_modules') -PathType Container)) { Invoke-Checked npm.cmd @('ci') }
            # Both checks must pass before the archive is created or uploaded.
            $frontendTasks = @(
                @{ Name='type-check'; Command='npm.cmd'; Arguments=@('run','type-check'); WorkingDirectory=$webRoot },
                @{ Name='vite'; Command='npm.cmd'; Arguments=@('run','build-only','--','--outDir',$dist); WorkingDirectory=$webRoot }
            )
            if (!$FullFrontend) { $frontendTasks += @{ Name='frontend-inventory'; Source=(Join-Path $PSScriptRoot 'deploy-cloud.py'); Options=$connectionOptions; Server=$server } }
            $frontendResults = Invoke-ParallelTasks $frontendTasks
            $index = Join-Path $dist 'index.html'
            $assets = Join-Path $dist 'assets'
            if (!(Test-Path -LiteralPath $index -PathType Leaf)) { throw "缺少前端首页文件： $index" }
            if (!(Test-Path -LiteralPath $assets -PathType Container)) { throw "缺少前端静态资源目录： $assets" }
            $baseline = if ($FullFrontend) { $null } else { ($frontendResults['frontend-inventory'].Lines -join "`n") | ConvertFrom-Json }
            if (!$FullFrontend -and ($null -eq $baseline -or $null -eq $baseline.files)) { throw '读取前端增量基准失败，已停止发布。' }
            $files = @{}
            $changed = [Collections.Generic.List[string]]::new()
            [long]$fullBytes = 0
            [long]$changedBytes = 0
            foreach ($file in Get-ChildItem -LiteralPath $dist -Recurse -File) {
                $relative = $file.FullName.Substring($dist.Length + 1).Replace('\', '/')
                if ($relative -eq 'frame-release.txt') { throw '前端产物包含保留的版本标记文件' }
                $digest = (Get-Sha256Hex $file.FullName)
                $files[$relative] = $digest
                $fullBytes += $file.Length
                $previous = if ($baseline -and $baseline.version) { $baseline.files.PSObject.Properties[$relative] } else { $null }
                # PowerShell property lookup ignores case; Linux baseline paths do not.
                if (!$previous -or $previous.Name -cne $relative -or $previous.Value -cne $digest) { $changed.Add('./' + $relative); $changedBytes += $file.Length }
            }
            $baseVersion = if ($baseline -and $baseline.version) { [string]$baseline.version } else { $null }
            [IO.File]::WriteAllText((Join-Path $stage 'frontend-files.json'), (@{ base_version = $baseVersion; files = $files } | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))
            $entriesFile = Join-Path $stage 'frontend-entries.txt'
            [IO.File]::WriteAllLines($entriesFile, $changed, [Text.UTF8Encoding]::new($false))
            try { Invoke-Checked tar @('-czf', (Join-Path $stage 'web.tar.gz'), '-C', $dist, '-T', $entriesFile) }
            finally { Remove-Item -LiteralPath $entriesFile -ErrorAction SilentlyContinue }
            $archiveEntries = & tar -tzf (Join-Path $stage 'web.tar.gz')
            if ($LASTEXITCODE -ne 0 -or ((@($changed.ToArray() | Sort-Object) -join "`n") -cne (@($archiveEntries | Where-Object { $_ } | Sort-Object) -join "`n"))) {
                throw "前端发布包校验失败： $(Join-Path $stage 'web.tar.gz')"
            }
            Write-Host ('[提示] 前端共 {0} 个文件，本次打包 {1} 个，复用 {2} 个；打包前体积 {3:N2} MB / 全量 {4:N2} MB，压缩包 {5:N2} MB。' -f $files.Count, $changed.Count, ($files.Count - $changed.Count), ($changedBytes / 1MB), ($fullBytes / 1MB), ((Get-Item -LiteralPath (Join-Path $stage 'web.tar.gz')).Length / 1MB))
        } finally { $env:VITE_API_BASE_URL = $oldApi; Pop-Location }
        $frontendWatch.Stop()
        Write-Host ('[完成] 前端构建和打包成功，耗时 {0:N1} 秒' -f $frontendWatch.Elapsed.TotalSeconds)
    }
    if ($Target -in @('all', 'backend')) {
        $backendWatch = [Diagnostics.Stopwatch]::StartNew()
        Write-Host '[提示] 正在编译 .NET 后端并生成 Linux 发布包。'
        $publish = Join-Path $stage 'publish'
        $tasks = @(@{ Name='publish'; Command='dotnet'; Arguments=@('publish', (Join-Path $projectRoot 'api/API.csproj'), '-c', 'Release', '-r', 'linux-x64', '--self-contained', 'false', '-o', $publish, '/p:UseAppHost=false', '/p:EnableDefaultContentItems=false') })
        if (!$FullBackend) {
            Write-Host '[提示] 正在并行读取服务器增量基准和编译后端。'
            $tasks += @{ Name='inventory'; Source=(Join-Path $PSScriptRoot 'deploy-cloud.py'); Options=$connectionOptions; Server=$server }
        }
        $taskResults = Invoke-ParallelTasks $tasks
        $baseline = if ($FullBackend) { $null } else { ($taskResults.inventory.Lines -join "`n") | ConvertFrom-Json }
        if (!$FullBackend -and $null -eq $baseline) { throw '读取后端增量基准失败；可使用 -FullBackend 执行全量发布。' }
        foreach ($name in @('API.dll', 'API.deps.json', 'API.runtimeconfig.json', 'API.xml', 'libSkiaSharp.so')) {
            if (!(Test-Path -LiteralPath (Join-Path $publish $name) -PathType Leaf)) { throw "缺少 Linux 后端发布文件： $name" }
        }
        if (Get-ChildItem -LiteralPath $publish -Filter 'appsettings*.json') { throw '后端产物中意外包含源码配置文件，已停止发布' }
        $files = @{}
        $changed = [Collections.Generic.List[string]]::new()
        [long]$fullBytes = 0
        [long]$changedBytes = 0
        foreach ($file in Get-ChildItem -LiteralPath $publish -Recurse -File) {
            $relative = $file.FullName.Substring($publish.Length + 1).Replace('\', '/')
            $digest = (Get-Sha256Hex $file.FullName)
            $files[$relative] = $digest
            $fullBytes += $file.Length
            $previous = if ($baseline -and $baseline.version) { $baseline.files.PSObject.Properties[$relative] } else { $null }
            # A case-only rename must be uploaded even when its content is unchanged.
            if (!$previous -or $previous.Name -cne $relative -or $previous.Value -cne $digest) {
                $changed.Add('./' + $relative)
                $changedBytes += $file.Length
            }
        }
        $baseVersion = if ($baseline -and $baseline.version) { [string]$baseline.version } else { $null }
        [IO.File]::WriteAllText((Join-Path $stage 'backend-files.json'), (@{ base_version = $baseVersion; files = $files } | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))
        $entriesFile = Join-Path $stage 'backend-entries.txt'
        [IO.File]::WriteAllLines($entriesFile, $changed, [Text.UTF8Encoding]::new($false))
        try {
            Invoke-Checked tar @('-czf', (Join-Path $stage 'backend.tar.gz'), '-C', $publish, '-T', $entriesFile)
        } finally { Remove-Item -LiteralPath $entriesFile -ErrorAction SilentlyContinue }
        $backendEntries = & tar -tzf (Join-Path $stage 'backend.tar.gz')
        if ($LASTEXITCODE -ne 0 -or ((@($changed.ToArray() | Sort-Object) -join "`n") -cne (@($backendEntries | Where-Object { $_ } | Sort-Object) -join "`n"))) { throw '后端增量包校验失败' }
        Write-Host ('[提示] 后端共 {0} 个文件，本次打包 {1} 个，复用 {2} 个；打包前体积 {3:N2} MB / 全量 {4:N2} MB，压缩包 {5:N2} MB。' -f $files.Count, $changed.Count, ($files.Count - $changed.Count), ($changedBytes / 1MB), ($fullBytes / 1MB), ((Get-Item -LiteralPath (Join-Path $stage 'backend.tar.gz')).Length / 1MB))
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Dockerfile') -Destination (Join-Path $stage 'Dockerfile')
        # Upload only the selected cloud runtime configuration, never local alternatives.
        $catalog = $deployment.Catalog
        [IO.File]::WriteAllText((Join-Path $stage 'backend-target.json'), (@{ database = $catalog } | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
        [IO.File]::WriteAllText((Join-Path $stage 'appsettings.json'), ($settings | ConvertTo-Json -Depth 100), [Text.UTF8Encoding]::new($false))
        $backendWatch.Stop()
        Write-Host ('[完成] 后端构建和打包成功，耗时 {0:N1} 秒' -f $backendWatch.Elapsed.TotalSeconds)
    }

$seconds=if($Target -eq 'frontend'){$frontendWatch.Elapsed.TotalSeconds}else{$backendWatch.Elapsed.TotalSeconds}
[pscustomobject]@{ReleaseBuild=$Target;Seconds=$seconds}
