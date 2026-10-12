using API.Entities;
using API.Repositories;
namespace API.Services;

/// <summary>
/// 只返回当前组织且有权查看的运行摘要 不公开账号密码和任务参数
/// </summary>
/// <param name="repository">组织数据访问仓储</param>
/// <param name="current">当前认证用户</param>
/// <param name="config">应用配置</param>
public sealed class InfrastructureOverviewService(IntegrationAdminRepository repository, CurrentUser current, IConfiguration config)
{
    /// <summary>
    /// 按当前组织权限汇总邮件 Redis 和任务状态 供工作台展示
    /// </summary>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<object> SnapshotAsync()
    {
        var today = DateTime.UtcNow.Date;
        object? mail = null, redis = null, jobs = null;
        if (await current.CanAsync("mail:read"))
        {
            var account = await repository.FirstAsync<MailAccount>();
            mail = new { configured = account is not null, enabled = account?.Enabled ?? false,
                sentToday = await repository.CountAsync<MailDeliveryLog>(x => x.CreatedAt >= today && x.IsSuccess),
                failedToday = await repository.CountAsync<MailDeliveryLog>(x => x.CreatedAt >= today && !x.IsSuccess),
                drafts = await repository.CountAsync<MailMessageRecord>(x => x.Status == "Draft" || x.Status == "Failed") };
        }
        if (await current.CanAsync("redis:read"))
        {
            var connection = await repository.FirstAsync<RedisConnectionSetting>();
            redis = new { configured = connection is not null, enabled = connection?.Enabled ?? false,
                database = connection?.Database, ssl = connection?.Ssl ?? false,
                fallback = config.GetValue<bool>("Infrastructure:Redis:Enabled") ? "Redis" : "Memory" };
        }
        if (await current.CanAsync("scheduled-jobs:read"))
            jobs = new { enabled = config.GetValue<bool>("Infrastructure:Scheduler:Enabled"),
                total = await repository.CountAsync<ManagedScheduledJob>(x => true),
                active = await repository.CountAsync<ManagedScheduledJob>(x => x.Enabled),
                running = await repository.CountAsync<ScheduledJobRun>(x => x.Status == "Running"),
                successToday = await repository.CountAsync<ScheduledJobRun>(x => x.CreatedAt >= today && x.Status == "Success"),
                failedToday = await repository.CountAsync<ScheduledJobRun>(x => x.CreatedAt >= today && x.Status == "Failed") };
        return new { mail, redis, jobs, updatedAt = DateTime.UtcNow };
    }
}
