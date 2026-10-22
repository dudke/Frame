using API.Domains.Personal.Couple.Repositories;
using Quartz;

namespace API.Infrastructure;

/// <summary>
/// 复用项目 Quartz 调度的持久化提醒扫描 无第三方推送依赖
/// </summary>
/// <param name="repository">提醒投递仓储</param>
/// <param name="logger">日志</param>
[DisallowConcurrentExecution]
public sealed class CoupleReminderJob(CoupleReminderRepository repository, ILogger<CoupleReminderJob> logger) : IJob
{
    /// <summary>
    /// 失败写日志 下一分钟重试 保留发送账本
    /// </summary>
    /// <param name="context">Quartz 执行上下文</param>
    /// <returns>后台任务</returns>
    public async Task Execute(IJobExecutionContext context)
    {
        try { await repository.Dispatch(context.CancellationToken); }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested) { }
        catch (Exception error) { logger.LogError(error, "情侣提醒投递失败 下次调度重试"); throw; }
    }
}
