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
