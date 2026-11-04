using Quartz;
using API.Domains.Logs.Repositories;

namespace API.Infrastructure;

/// <summary>
/// 持续回收失效连接 进程异常退出后由后续实例根据租约修正状态
/// </summary>
/// <param name="scopes">独立服务作用域</param>
[DisallowConcurrentExecution]
public sealed class PresenceMonitor(IServiceScopeFactory scopes) : IJob
{
    private static bool needsBackfill = true;
    /// <summary>同步在线状态与历史时长。</summary>
    public async Task Execute(IJobExecutionContext context)
    {
        using var scope = scopes.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<PresenceRepository>();
        if (needsBackfill) { await repository.BackfillDurationsAsync(); needsBackfill = false; }
        await repository.ReconcileAsync();
    }
}
