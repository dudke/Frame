using API.Authentication.Services;
using API.Common.Services;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Repositories;
using API.Domains.Logs.Entities;
using API.Domains.Platform.Entities;
using API.Infrastructure;
using API.Tools.Common;
using Quartz;
using System.ComponentModel.DataAnnotations;
namespace API.Domains.Configuration.Services;

/// <summary>
/// 任务维护输入 Cron 使用 Quartz 六或七字段表达式
/// </summary>
/// <param name="Code">组织内业务编码</param>
/// <param name="Name">名称</param>
/// <param name="Cron">Quartz 六或七字段 Cron 表达式</param>
/// <param name="TimeZone">任务运行时区 支持 正八区 等 UTC 偏移</param>
/// <param name="Task">已注册的任务处理器编码</param>
/// <param name="Payload">待发送的 JSON 载荷</param>
/// <param name="Enabled">是否启用</param>
/// <param name="TaskGroup">任务组名称 可重复</param>
/// <param name="UpdatedAt">读取时的并发版本 更新时必须携带</param>
public sealed record ManagedJobInput([Required, StringLength(100)] string Code, [Required, StringLength(100)] string Name,
    [Required, StringLength(100)] string Cron, [Required, StringLength(100)] string TimeZone,
    [Required] string Task, [Required, StringLength(100000)] string Payload, bool Enabled, [StringLength(100)] string TaskGroup = "默认任务组", DateTime? UpdatedAt = null);
/// <summary>
/// 任务定义持久化 即时调度和执行日志查询的业务入口
/// </summary>
/// <param name="repository">组织数据访问仓储</param>
/// <param name="organization">已验证的当前组织上下文</param>
/// <param name="http">当前 HTTP 请求访问器</param>
/// <param name="services">当前依赖注入服务提供器</param>
/// <param name="configuration">应用配置</param>
/// <param name="current">当前认证用户</param>
/// <param name="audit">业务操作审计服务</param>
public sealed class JobAdminService(IntegrationAdminRepository repository, OrganizationContext organization,
    IHttpContextAccessor http, IServiceProvider services, IConfiguration configuration, CurrentUser current, SystemInfrastructureService audit)
{
    /// <summary>
    /// 查询当前组织任务 兼容关键词并支持公共字段条件
    /// </summary>
    /// <param name="page">页码 从一开始</param>
    /// <param name="size">每页记录数</param>
    /// <param name="search">兼容的关键词筛选</param>
    /// <param name="filters">统一字段查询条件 JSON</param>
    /// <returns>当前页记录 总数及分页信息</returns>
    public Task<PageResponse<ManagedScheduledJob>> PageAsync(int page, int size, string? search, string? filters = null)
        => repository.PageAsync<ManagedScheduledJob>(page, size, x => search == null || search == "" || x.Name.Contains(search) || x.Code.Contains(search) || x.TaskGroup.Contains(search), filters);
    /// <summary>
    /// 查询运行日志 指定任务时保留 jobId 固定范围
    /// </summary>
    /// <param name="page">页码 从一开始</param>
    /// <param name="size">每页记录数</param>
    /// <param name="jobId">固定任务主键 为空时查询全部可访问任务</param>
    /// <param name="search">兼容的关键词筛选</param>
    /// <param name="status">运行状态筛选</param>
    /// <param name="filters">统一字段查询条件 JSON</param>
    /// <returns>当前页记录 总数及分页信息</returns>
    public Task<PageResponse<ScheduledJobRun>> LogsAsync(int page, int size, long? jobId, string? search, string? status, string? filters = null)
    {
        var hasJob = jobId.HasValue;
        var selectedJob = jobId.GetValueOrDefault();
        var keyword = search?.Trim() ?? "";
        var state = status ?? "";
        return repository.PageAsync<ScheduledJobRun>(page, size, x => (!hasJob || x.JobId == selectedJob)
            && (keyword == "" || x.JobName.Contains(keyword)) && (state == "" || x.Status == state), filters);
    }
    /// <summary>
    /// 校验 Cron 时区及处理器 保存数据库后更新调度
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<ManagedScheduledJob> SaveAsync(long? id, ManagedJobInput input)
    {
        SystemInfrastructureService.Code(input.Code);
        if (!CronExpression.IsValidExpression(input.Cron)) throw new BusinessException("Cron格式无效，请使用含秒的Quartz六或七字段表达式");
        try { JobTimeZone.Resolve(input.TimeZone); } catch { throw new BusinessException("时区无效"); }
        if (input.Task is not ("heartbeat" or "email" or "webhook")) throw new BusinessException("不支持的任务处理器");
        if (input.Task == "email") await current.RequireAsync("mail:send");
        if (input.Task == "webhook") await current.RequireAsync("webhook:send");
        try { using var json = System.Text.Json.JsonDocument.Parse(input.Payload); if (json.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object) throw new Exception(); }
        catch { throw new BusinessException("任务参数必须为JSON对象"); }
        var row = id.HasValue ? await repository.GetAsync<ManagedScheduledJob>(id.Value) ?? throw new BusinessException("任务不存在", HttpStatusCode.NotFound) : new ManagedScheduledJob();
        if (id.HasValue && row.UpdatedAt != input.UpdatedAt) throw new BusinessException("数据已被其他人修改，请刷新后重试", HttpStatusCode.Conflict);
        row.Code = input.Code; row.Name = input.Name; row.Cron = input.Cron; row.TimeZone = input.TimeZone; row.Task = input.Task; row.Payload = input.Payload; row.Enabled = input.Enabled;
        row.TaskGroup = string.IsNullOrWhiteSpace(input.TaskGroup) ? "默认任务组" : input.TaskGroup.Trim();
        await repository.SaveAsync(row, CurrentUser.ActorId(http.HttpContext));
        await audit.AuditAsync(id.HasValue ? "scheduled-jobs:update" : "scheduled-jobs:create", row.Code);
        if (configuration.GetValue<bool>("Infrastructure:Scheduler:Enabled"))
            await PersistentScheduleSync.ApplyAsync(await services.GetRequiredService<ISchedulerFactory>().GetScheduler(), row, organization.RequiredId);
        return row;
    }
    /// <summary>
    /// 校验任务后提交立即执行请求 结果写入运行日志
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task TriggerAsync(long id, CancellationToken token)
    {
        if (!configuration.GetValue<bool>("Infrastructure:Scheduler:Enabled")) throw new BusinessException("调度器未启用，请设置Infrastructure:Scheduler:Enabled", HttpStatusCode.ServiceUnavailable);
        var row = await repository.GetAsync<ManagedScheduledJob>(id) ?? throw new BusinessException("任务不存在", HttpStatusCode.NotFound);
        if (row.Task == "email") await current.RequireAsync("mail:send");
        if (row.Task == "webhook") await current.RequireAsync("webhook:send");
        var scheduler = await services.GetRequiredService<ISchedulerFactory>().GetScheduler(token);
        await PersistentScheduleSync.ApplyAsync(scheduler, row, organization.RequiredId);
        await scheduler.TriggerJob(PersistentScheduleSync.Key(organization.RequiredId, id), new JobDataMap { ["trigger"] = "Manual" }, token);
        await audit.AuditAsync("scheduled-jobs:trigger", row.Code);
    }
    /// <summary>
    /// 软删除任务并同步移除 Quartz 调度
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>异步操作完成任务</returns>
    public async Task DeleteAsync(long id)
    {
        var row = await repository.GetAsync<ManagedScheduledJob>(id) ?? throw new BusinessException("任务不存在", HttpStatusCode.NotFound);
        row.IsDeleted = true;
        await repository.SaveAsync(row, CurrentUser.ActorId(http.HttpContext));
        await audit.AuditAsync("scheduled-jobs:delete", row.Code);
        if (configuration.GetValue<bool>("Infrastructure:Scheduler:Enabled"))
            await (await services.GetRequiredService<ISchedulerFactory>().GetScheduler()).DeleteJob(PersistentScheduleSync.Key(organization.RequiredId, id));
    }
}
