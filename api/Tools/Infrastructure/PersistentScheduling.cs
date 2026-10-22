using API.Domains.Configuration.Dtos;
using API.Common.Services;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Repositories;
using API.Domains.Configuration.Services;
using API.Domains.Logs.Entities;
using API.Domains.Platform.Entities;
using API.Tools.Common;
using Quartz;
using Quartz.Impl.Matchers;
using System.Diagnostics;
using System.Text.Json;
namespace API.Infrastructure;

/// <summary>
/// 从组织业务表重建Quartz调度 独立于Quartz自身的RAM调度状态
/// </summary>
/// <param name="factory">数据库连接工厂</param>
/// <param name="schedulers">Quartz 调度器工厂</param>
/// <param name="logger">结构化日志记录器</param>
public sealed class PersistentScheduleSync(DatabaseFactory factory, ISchedulerFactory schedulers, ILogger<PersistentScheduleSync> logger) : BackgroundService
{
    /// <summary>
    /// 串行同步任务计划 避免重复注册
    /// </summary>
    private static readonly SemaphoreSlim ScheduleGate = new(1, 1);
    /// <summary>
    /// 以组织与任务主键生成稳定调度键 避免跨组织冲突
    /// </summary>
    /// <param name="org">任务所属组织标识</param>
    /// <param name="id">记录主键</param>
    /// <returns>操作处理结果</returns>
    public static JobKey Key(long org, long id) => new($"{org}:{id}", "managed");
    /// <summary>
    /// 串行应用任务调度变更 防止维护请求与恢复轮询竞争
    /// </summary>
    /// <param name="scheduler">Quartz 调度器</param>
    /// <param name="row">待保存的实体记录</param>
    /// <param name="org">任务所属组织标识</param>
    /// <returns>异步操作完成任务</returns>
    public static async Task ApplyAsync(IScheduler scheduler, ManagedScheduledJob row, long org)
    {
        await ScheduleGate.WaitAsync();
        try { await ApplyCoreAsync(scheduler, row, org); }
        finally { ScheduleGate.Release(); }
    }
    /// <summary>
    /// 更新任务定义与触发器 停用时移除触发器 配置未变时保留原调度
    /// </summary>
    /// <param name="scheduler">Quartz 调度器</param>
    /// <param name="row">待保存的实体记录</param>
    /// <param name="org">任务所属组织标识</param>
    /// <returns>异步操作完成任务</returns>
    private static async Task ApplyCoreAsync(IScheduler scheduler, ManagedScheduledJob row, long org)
    {
        var key = Key(org, row.Id);
        var job = JobBuilder.Create<PersistedScheduledJob>().WithIdentity(key).StoreDurably()
            .UsingJobData("organization", org.ToString()).UsingJobData("id", row.Id.ToString()).Build();
        await scheduler.AddJob(job, replace: true);
        var triggerKey = new TriggerKey(key.Name, "managed");
        if (!row.Enabled) { await scheduler.UnscheduleJob(triggerKey); return; }
        var trigger = TriggerBuilder.Create().WithIdentity(triggerKey).ForJob(key)
            .WithCronSchedule(row.Cron, c => c.InTimeZone(JobTimeZone.Resolve(row.TimeZone)).WithMisfireHandlingInstructionDoNothing()).Build();
        var existing = await scheduler.GetTrigger(triggerKey) as ICronTrigger;
        if (existing is not null && existing.CronExpressionString == row.Cron && existing.TimeZone.Id == JobTimeZone.Resolve(row.TimeZone).Id) return;
        if (existing is null) await scheduler.ScheduleJob(trigger); else await scheduler.RescheduleJob(triggerKey, trigger);
    }
    /// <summary>
    /// 从有效组织数据库定期恢复任务 并移除已停用或删除的调度
    /// </summary>
    /// <param name="stoppingToken">服务停止令牌</param>
    /// <returns>异步操作完成任务</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var scheduler = await schedulers.GetScheduler(stoppingToken);
                using var catalog = factory.Create(factory.CatalogName);
                var orgs = await catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.Enabled && x.IsReady).ToListAsync();
                var active = new HashSet<JobKey>();
                foreach (var org in orgs)
                {
                    using var db = factory.Create(org.DatabaseName);
                    var rows = await db.Queryable<ManagedScheduledJob>().Where(x => !x.IsDeleted && x.OrganizationId == org.Id).ToListAsync();
                    foreach (var row in rows) { await ApplyAsync(scheduler, row, org.Id); active.Add(Key(org.Id, row.Id)); }
                }
                foreach (var key in await scheduler.GetJobKeys(GroupMatcher<JobKey>.GroupEquals("managed"), stoppingToken))
                    if (!active.Contains(key)) await scheduler.DeleteJob(key, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error) { logger.LogWarning(error, "数据库任务调度同步失败，30秒后重试"); }
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); } catch (OperationCanceledException) { break; }
        }
    }
}

/// <summary>
/// 执行数据库任务 按任务组织建立依赖作用域并持久化运行结果
/// </summary>
/// <param name="factory">数据库连接工厂</param>
/// <param name="services">当前依赖注入服务提供器</param>
/// <param name="organization">已验证的当前组织上下文</param>
/// <param name="logger">结构化日志记录器</param>
[DisallowConcurrentExecution]
public sealed class PersistedScheduledJob(DatabaseFactory factory, IServiceProvider services, OrganizationContext organization,
    ILogger<PersistedScheduledJob> logger) : IJob
{
    /// <summary>
    /// 创建运行记录后执行处理器 最终保存结果 结束时间与耗时
    /// </summary>
    /// <param name="context">当前请求或任务执行上下文</param>
    /// <returns>异步操作完成任务</returns>
    public async Task Execute(IJobExecutionContext context)
    {
        var orgId = long.Parse(context.MergedJobDataMap.GetString("organization")!);
        var id = long.Parse(context.MergedJobDataMap.GetString("id")!);
        using var catalog = factory.Create(factory.CatalogName);
        var org = await catalog.Queryable<Organization>().Where(x => x.Id == orgId && !x.IsDeleted && x.Enabled && x.IsReady).FirstAsync();
        if (org is null) return;
        organization.Establish(org.Id, false, org.DatabaseName);
        var repository = services.GetRequiredService<IntegrationAdminRepository>();
        var job = await repository.GetAsync<ManagedScheduledJob>(id);
        if (job is null || (!job.Enabled && context.MergedJobDataMap.GetString("trigger") != "Manual")) return;
        var run = new ScheduledJobRun { JobId = id, JobName = job.Name, Trigger = context.MergedJobDataMap.GetString("trigger") ?? "Cron",
            Result = $"[{DateTime.UtcNow:O}] 开始执行，任务：{job.Name}，处理器：{job.Task}，运行ID：{context.FireInstanceId}" };
        await repository.SaveAsync(run, job.CreatedByUserId);
        var watch = Stopwatch.StartNew();
        try
        {
            switch (job.Task)
            {
                case "heartbeat": await services.GetRequiredService<IEventBus>().PublishAsync(new SchedulerHeartbeat(DateTime.UtcNow), context.CancellationToken); break;
                case "email":
                    var mail = JsonSerializer.Deserialize<MailDraftInput>(job.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new InvalidOperationException("邮件参数为空");
                    System.ComponentModel.DataAnnotations.Validator.ValidateObject(mail, new(mail), true);
                    await services.GetRequiredService<MailAdminService>().SendImmediateAsync(mail, context.CancellationToken); break;
                case "webhook":
                    using (var json = JsonDocument.Parse(job.Payload))
                        await services.GetRequiredService<IWebhookSender>().SendAsync(json.RootElement.GetProperty("endpoint").GetString()!, json.RootElement.GetProperty("payload"), context.CancellationToken);
                    break;
                default: throw new InvalidOperationException("未知任务处理器");
            }
            run.Status = "Success"; run.Result += $"\n[{DateTime.UtcNow:O}] 执行成功，处理器已完成";
        }
        catch (Exception error)
        {
            run.Status = "Failed"; run.Result += $"\n[{DateTime.UtcNow:O}] 执行失败（{error.GetType().Name}）" +
                (error is BusinessException business ? "：" + business.Message : "，请按任务ID和运行ID查询服务器日志");
            logger.LogError(error, "持久化任务执行失败 JobId={JobId} RunId={RunId}", id, run.Id);
        }
        finally { run.CompletedAt = DateTime.UtcNow; run.ElapsedMilliseconds = watch.ElapsedMilliseconds; await repository.SaveAsync(run, job.CreatedByUserId); }
    }
}
