#requires -Version 5.1
# 只构建和校验独立产物；上传及启用统一由 publish-cloud.ps1 执行。
[CmdletBinding()]
param([Parameter(Mandatory)][ValidateSet('frontend','backend')][string]$Target,[Parameter(Mandatory)][string]$Stage,[Parameter(Mandatory)][string]$Server,[switch]$FullBackend)
$ErrorActionPreference='Stop'
$env:DOTNET_CLI_UI_LANGUAGE='zh-Hans'
$projectRoot=Split-Path -Parent $PSScriptRoot
$expectedRoot=[IO.Path]::GetFullPath((Join-Path $projectRoot '.validation'))+[IO.Path]::DirectorySeparatorChar
$stage=[IO.Path]::GetFullPath($Stage)
if(!$stage.StartsWith($expectedRoot,[StringComparison]::OrdinalIgnoreCase) -or !(Test-Path -LiteralPath $stage -PathType Container)){throw '无效的独立构建目录'}
$server=$Server
$connectionOptions=@('-o','BatchMode=yes','-o','ConnectTimeout=10','-o','ServerAliveInterval=15','-o','ServerAliveCountMax=2','-o','ClearAllForwardings=yes')
function Invoke-Checked {param([string]$Command,[string[]]$Arguments) & $Command @Arguments; if($LASTEXITCODE -ne 0){throw "$Command 执行失败（退出码 $LASTEXITCODE）"}}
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
            # Invoke the existing tasks directly: npm-run-all can consume Vite CLI options.
            Invoke-Checked npm.cmd @('run', 'type-check')
            Invoke-Checked npm.cmd @('run', 'build-only', '--', '--outDir', $dist)
            $index = Join-Path $dist 'index.html'
            $assets = Join-Path $dist 'assets'
            if (!(Test-Path -LiteralPath $index -PathType Leaf)) { throw "缺少前端首页文件： $index" }
            if (!(Test-Path -LiteralPath $assets -PathType Container)) { throw "缺少前端静态资源目录： $assets" }
            Invoke-Checked tar @('-czf', (Join-Path $stage 'web.tar.gz'), '-C', $dist, '.')
            $archiveEntries = & tar -tzf (Join-Path $stage 'web.tar.gz')
            if ($LASTEXITCODE -ne 0 -or './index.html' -notin $archiveEntries -or !($archiveEntries -match '^\./assets/')) {
                throw "前端发布包校验失败： $(Join-Path $stage 'web.tar.gz')"
            }
        } finally { $env:VITE_API_BASE_URL = $oldApi; Pop-Location }
        $frontendWatch.Stop()
        Write-Host ('[完成] 前端构建和打包成功，耗时 {0:N1} 秒' -f $frontendWatch.Elapsed.TotalSeconds)
    }
    if ($Target -in @('all', 'backend')) {
        $backendWatch = [Diagnostics.Stopwatch]::StartNew()
        Write-Host '[提示] 正在编译 .NET 后端并生成 Linux 发布包。'
        $publish = Join-Path $stage 'publish'
        Invoke-Checked dotnet @('publish', (Join-Path $projectRoot 'api/API.csproj'), '-c', 'Release', '-r', 'linux-x64', '--self-contained', 'false', '-o', $publish, '/p:UseAppHost=false', '/p:EnableDefaultContentItems=false')
        foreach ($name in @('API.dll', 'API.deps.json', 'API.runtimeconfig.json', 'API.xml', 'libSkiaSharp.so')) {
            if (!(Test-Path -LiteralPath (Join-Path $publish $name) -PathType Leaf)) { throw "缺少 Linux 后端发布文件： $name" }
        }
        if (Get-ChildItem -LiteralPath $publish -Filter 'appsettings*.json') { throw '后端产物中意外包含源码配置文件，已停止发布' }
        $baseline = $null
        if (!$FullBackend) {
            Write-Host '[提示] 正在读取服务器当前后端文件摘要，准备增量上传。'
            $inventoryJson = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'deploy-cloud.py') -Raw -Encoding UTF8 | & ssh @connectionOptions -T $server 'python3 - backend-inventory'
            if ($LASTEXITCODE -ne 0) { throw '读取后端增量基准失败；可使用 -FullBackend 执行全量发布。' }
            $baseline = ($inventoryJson -join "`n") | ConvertFrom-Json
        }
        $files = @{}
        $changed = [Collections.Generic.List[string]]::new()
        [long]$fullBytes = 0
        [long]$changedBytes = 0
        foreach ($file in Get-ChildItem -LiteralPath $publish -Recurse -File) {
            $relative = $file.FullName.Substring($publish.Length + 1).Replace('\', '/')
            $digest = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            $files[$relative] = $digest
            $fullBytes += $file.Length
            $previous = if ($baseline -and $baseline.version) { $baseline.files.PSObject.Properties[$relative] } else { $null }
            if (!$previous -or $previous.Value -cne $digest) {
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
