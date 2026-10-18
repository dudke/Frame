using API.Domains.Logs.Repositories;

namespace API.Infrastructure;

/// <summary>
/// 持续回收失效连接 进程异常退出后由后续实例根据租约修正状态
/// </summary>
/// <param name="scopes">独立服务作用域</param>
/// <param name="logger">后台异常日志</param>
public sealed class PresenceMonitor(IServiceScopeFactory scopes, ILogger<PresenceMonitor> logger) : BackgroundService
{
    /// <summary>
    /// 每五秒处理断开和会话撤销 不依赖浏览器主动上报离线
    /// </summary>
    /// <param name="stoppingToken">服务停止信号</param>
    /// <returns>后台任务</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        var needsBackfill = true;
        try
        {
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var repository = scope.ServiceProvider.GetRequiredService<PresenceRepository>();
                    if (needsBackfill) { await repository.BackfillDurationsAsync(); needsBackfill = false; }
                    await repository.ReconcileAsync();
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                { logger.LogError(exception, "上线记录状态同步失败"); }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
