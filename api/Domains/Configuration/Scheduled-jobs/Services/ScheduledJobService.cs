// 页面路由 /configuration/scheduled-jobs
using API.Infrastructure;
using API.Tools.Common;
using Quartz;

namespace API.Domains.Configuration.Services;

/// <summary>
/// 查询和触发应用配置中的静态 Quartz 任务 数据库任务由 JobAdminService 维护
/// </summary>
/// <param name="configuration">应用配置</param>
/// <param name="services">当前依赖注入服务提供器</param>
public sealed class ScheduledJobService(IConfiguration configuration, IServiceProvider services)
{
    /// <summary>
    /// 读取静态调度开关与配置任务定义
    /// </summary>
    /// <returns>操作处理结果</returns>
    public object List() => new { enabled = configuration.GetValue<bool>("Infrastructure:Scheduler:Enabled"),
        jobs = configuration.GetSection("Infrastructure:Scheduler:Jobs").Get<ScheduleDefinition[]>() ?? [] };
    /// <summary>读取本实例内置任务的实际调度状态。</summary>
    public async Task<object> InternalAsync(CancellationToken cancellationToken)
    {
        var scheduler = await services.GetRequiredService<ISchedulerFactory>().GetScheduler(cancellationToken);
        var definitions = new[]
        {
            ("news-github", "internal", "GitHub 每日热点采集", "每 5 分钟检查，每个北京时间自然日采集一次"),
            ("news-chatgpt", "internal", "ChatGPT 资讯采集", "每分钟检查并采集"),
            ("news-summary", "internal", "资讯中文标题生成", "每分钟处理待生成标题"),
            ("presence-monitor", "internal", "在线状态巡检", "每 5 秒"),
            ("chat-monitor", "internal", "聊天连接巡检", "每 3 秒"),
            ("schedule-sync", "internal", "任务配置同步", "每 30 秒；仅在启用可维护任务调度时运行"),
            ("todo-reminders", "frame", "待办提醒", "每分钟；仅在启用可维护任务调度时运行"),
            ("couple-reminders", "frame", "共享空间提醒", "每分钟；仅在启用可维护任务调度时运行")
        };
        var rows = new List<object>();
        foreach (var (name, group, title, interval) in definitions)
        {
            var key = new JobKey(name, group);
            var exists = await scheduler.CheckExists(key, cancellationToken);
            var triggers = exists ? await scheduler.GetTriggersOfJob(key, cancellationToken) : [];
            var trigger = triggers.FirstOrDefault();
            var state = trigger is null ? "未启用" : (await scheduler.GetTriggerState(trigger.Key, cancellationToken)).ToString();
            rows.Add(new { name, title, interval, state, nextFireAt = trigger?.GetNextFireTimeUtc(), previousFireAt = trigger?.GetPreviousFireTimeUtc() });
        }
        return new { schedulerStarted = scheduler.IsStarted && !scheduler.InStandbyMode && !scheduler.IsShutdown, items = rows };
    }
    /// <summary>
    /// 校验调度开关及任务存在性后提交单次执行
    /// </summary>
    /// <param name="name">名称</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task TriggerAsync(string name, CancellationToken cancellationToken)
    {
        if (!configuration.GetValue<bool>("Infrastructure:Scheduler:Enabled")) throw new BusinessException("定时任务未启用", HttpStatusCode.ServiceUnavailable);
        var scheduler = await services.GetRequiredService<ISchedulerFactory>().GetScheduler(cancellationToken);
        var key = new JobKey(name, "frame");
        if (!await scheduler.CheckExists(key, cancellationToken)) throw new BusinessException("任务不存在", HttpStatusCode.NotFound);
        await scheduler.TriggerJob(key, cancellationToken);
    }
}
