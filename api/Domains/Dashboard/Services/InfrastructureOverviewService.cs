// 页面路由 /
using API.Authentication.Services;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Repositories;
using API.Domains.Logs.Entities;
namespace API.Domains.Dashboard.Services;

/// <summary>
/// 只返回当前组织且有权查看的运行摘要 不公开账号密码和任务参数
/// </summary>
/// <param name="repository">组织数据访问仓储</param>
/// <param name="current">当前认证用户</param>
/// <param name="config">应用配置</param>
/// <param name="runtime">应用 Redis 实际连接状态</param>
public sealed class InfrastructureOverviewService(IntegrationAdminRepository repository, CurrentUser current, IConfiguration config, API.Infrastructure.RedisRuntimeStatus runtime)
{
    /// <summary>
    /// 按当前组织权限汇总邮件 Redis 和任务状态 供工作台展示
    /// </summary>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<object> SnapshotAsync()
    {
        var canMail = await current.CanAsync("mail:read");
        var canRedis = await current.CanAsync("redis:read");
        var canJobs = await current.CanAsync("scheduled-jobs:read");
        var counts = await repository.OverviewCountsAsync(DateTime.UtcNow.Date, canMail, canJobs);
        object? mail = canMail ? new { configured = counts.MailConfigured, enabled = counts.MailEnabled,
            sentToday = counts.MailSent, failedToday = counts.MailFailed, drafts = counts.MailDrafts } : null;
        object? redis = null;
        if (canRedis)
        {
            var state = await runtime.SnapshotAsync();
            redis = new { configured = state.Enabled, enabled = state.Enabled, state.Connected,
                state.Database, state.Ssl, state.Milliseconds, source = "application",
                fallback = state.Enabled ? "Redis" : "Memory" };
        }
        object? jobs = canJobs ? new { enabled = config.GetValue<bool>("Infrastructure:Scheduler:Enabled"),
            total = counts.JobTotal, active = counts.JobActive, running = counts.JobRunning,
            successToday = counts.JobSuccess, failedToday = counts.JobFailed } : null;
        return new { mail, redis, jobs, updatedAt = DateTime.UtcNow };
    }
}
