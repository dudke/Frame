using Quartz;

namespace API.Infrastructure;

/// <summary>
/// 应用配置中的静态调度定义 区别于数据库维护任务
/// </summary>
public sealed class ScheduleDefinition
{
    /// <summary>
    /// 配置中的调度名称
    /// </summary>
    public string Name { get; set; } = "";
    /// <summary>
    /// 匹配 IScheduledTaskName 的处理器名称
    /// </summary>
    public string Task { get; set; } = "";
    /// <summary>
    /// Quartz 六或七字段 Cron 表达式
    /// </summary>
    public string Cron { get; set; } = "";
    /// <summary>
    /// 静态任务的运行时区标识
    /// </summary>
    public string TimeZone { get; set; } = "UTC";
}
/// <summary>
/// 静态定时处理器契约 通过名称匹配调度定义
/// </summary>
public interface IScheduledTask
{
    /// <summary>
    /// 处理器唯一名称 用于匹配调度定义
    /// </summary>
    string Name { get; }
    /// <summary>
    /// 执行处理器业务逻辑 支持调度取消
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    Task ExecuteAsync(CancellationToken cancellationToken);
}
/// <summary>
/// 心跳任务发布的 UTC 时间事件
/// </summary>
/// <param name="UtcTime">心跳触发的 UTC 时间</param>
public sealed record SchedulerHeartbeat(DateTime UtcTime);

/// <summary>
/// 内置心跳任务 可通过 EventBus 订阅 不发送外部通知
/// </summary>
/// <param name="events">进程内事件发布服务</param>
/// <param name="logger">结构化日志记录器</param>
public sealed class HeartbeatTask(IEventBus events, ILogger<HeartbeatTask> logger) : IScheduledTask
{
    /// <summary>
    /// 配置中的调度名称
    /// </summary>
    public string Name => "heartbeat";
    /// <summary>
    /// 发布当前 UTC 心跳事件并记录执行日志
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var message = new SchedulerHeartbeat(DateTime.UtcNow);
        await events.PublishAsync(message, cancellationToken);
        logger.LogInformation("定时心跳完成 UtcTime={UtcTime}", message.UtcTime);
    }
}

/// <summary>
/// Quartz 创建独立作用域 同一 JobKey 不重入 异常交由 Quartz 与 Serilog 记录
/// </summary>
/// <param name="tasks">已注册的定时任务处理器</param>
/// <param name="logger">结构化日志记录器</param>
[DisallowConcurrentExecution]
public sealed class ScheduledTaskJob(IEnumerable<IScheduledTask> tasks, ILogger<ScheduledTaskJob> logger) : IJob
{
    /// <summary>
    /// 按配置名称寻找处理器并执行 找不到时抛出调度异常
    /// </summary>
    /// <param name="context">当前请求或任务执行上下文</param>
    /// <returns>异步操作完成任务</returns>
    public async Task Execute(IJobExecutionContext context)
    {
        var name = context.MergedJobDataMap.GetString("task");
        var task = tasks.Single(x => x.Name == name);
        using var scope = logger.BeginScope(new Dictionary<string, object?> { ["JobName"] = context.JobDetail.Key.Name, ["FireInstanceId"] = context.FireInstanceId });
        try { await task.ExecuteAsync(context.CancellationToken); }
        catch (Exception error) { logger.LogError(error, "定时任务失败 Task={Task}", name); throw; }
    }
}
