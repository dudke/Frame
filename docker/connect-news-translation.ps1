#requires -Version 5.1
# 本机回环端口通过 SSH 连接云端翻译服务；不向公网开放翻译端口。
$ErrorActionPreference = 'Stop'
function Test-TranslationConnection {
    try {
        $request = [Net.WebRequest]::Create('http://127.0.0.1:15000/health')
        $request.Proxy = $null
        $request.Timeout = 3000
        $response = $request.GetResponse()
        try { return [int]$response.StatusCode -eq 200 }
        finally { $response.Dispose() }
    } catch { return $false }
}
if (Test-TranslationConnection) { Write-Host '[完成] 本机翻译连接已可用。'; exit 0 }
$server = $env:FRAME_DEPLOY_SERVER
if ([string]::IsNullOrWhiteSpace($server) -or $server.StartsWith('-') -or $server -notmatch '^[a-zA-Z0-9_.@:-]+$') { throw '请设置 FRAME_DEPLOY_SERVER（user@host）。' }
$remote = $env:FRAME_TRANSLATION_TARGET
if ([string]::IsNullOrWhiteSpace($remote) -or $remote -notmatch '^[a-zA-Z0-9_.-]+:[0-9]{1,5}$') { throw '请设置 FRAME_TRANSLATION_TARGET（内网主机:端口）。' }
$ssh = (Get-Command ssh.exe -ErrorAction Stop).Source
$arguments = @('-N', '-T', '-o', 'BatchMode=yes', '-o', 'ConnectTimeout=10', '-o', 'ExitOnForwardFailure=yes', '-o', 'ClearAllForwardings=no',
    '-o', 'ServerAliveInterval=30', '-o', 'ServerAliveCountMax=3', '-L', ("127.0.0.1:15000:" + $remote), $server)
$process = Start-Process -FilePath $ssh -ArgumentList $arguments -WindowStyle Hidden -PassThru
for ($attempt = 0; $attempt -lt 15; $attempt++) {
    Start-Sleep -Seconds 1
    if (Test-TranslationConnection) { Write-Host '[完成] 本机已通过 SSH 连接云端翻译服务。'; exit 0 }
    if ($process.HasExited) { throw 'SSH 隧道启动失败，请检查密钥、网络以及本机 15000 端口。' }
}
if (!$process.HasExited) { Stop-Process -Id $process.Id -ErrorAction SilentlyContinue }
throw '翻译服务连接超时，请检查云端服务及网络。'