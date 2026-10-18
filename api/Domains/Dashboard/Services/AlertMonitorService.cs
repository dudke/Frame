using API.Authentication.Services;
using API.Common.Services;
using API.Common.Repositories;
using API.Domains.Logs.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Dashboard.Services;
/// <summary>
/// 复用异常索引和操作耗时 提供权限范围内的异常告警与慢接口统计
/// </summary>
/// <param name="connections">组织及主库连接</param>
/// <param name="organization">请求组织上下文</param>
/// <param name="current">账号与功能权限</param>
/// <param name="permissions">日志数据范围</param>
/// <param name="exceptions">异常仓储</param>
/// <param name="configuration">慢接口阈值</param>
public sealed class AlertMonitorService(DatabaseConnections connections, OrganizationContext organization, CurrentUser current,
    DataPermissionService permissions, IRepository<ExceptionLog> exceptions, IConfiguration configuration)
{
    /// <summary>
    /// 查询今天摘要 连续趋势 最近异常及慢接口排行
    /// </summary>
    /// <returns>监控统计及可访问标记</returns>
    public async Task<object> SnapshotAsync()
    {
        var today = DateTime.UtcNow.Date;
        var days = Math.Clamp(configuration.GetValue("Monitoring:AlertTrendDays", 7), 1, 31);
        var start = today.AddDays(1 - days);
        var threshold = Math.Clamp(configuration.GetValue("Monitoring:SlowRequestMilliseconds", 1000), 100, 60000);
        object? errors = null, slow = null;
        if (await current.CanAsync("exception-logs:read"))
        {
            var org = organization.RequiredId;
            var includeGlobal = current.IsAdministrator && org == organization.LoginOrganizationId;
            var query = await permissions.ApplyAsync(connections.Catalog.Queryable<ExceptionLog>()
                .Where(x => !x.IsDeleted && (x.OrganizationId == org || includeGlobal && x.OrganizationId == null)));
            var trend = await query.Clone().Where(x => x.CreatedAt >= start).GroupBy(x => x.CreatedAt.Date)
                .Select(x => new MonitoringDay { Date = x.CreatedAt.Date, Count = SqlFunc.AggregateCount(x.Id) }).ToListAsync();
            var recent = await query.Clone().OrderBy(x => SqlFunc.IIF(x.AcknowledgedAt == null, 0, 1)).OrderByDescending(x => x.CreatedAt).Take(10)
                .Select(x => new { x.Id, x.Path, x.HttpMethod, x.ExceptionType, x.Summary, x.TraceId, x.CreatedAt, x.AcknowledgedAt }).ToListAsync();
            var counts = await query.Clone().Select(x => new {
                Today = SqlFunc.IsNull(SqlFunc.AggregateSum(SqlFunc.IIF(x.CreatedAt >= today, 1, 0)), 0),
                Pending = SqlFunc.IsNull(SqlFunc.AggregateSum(SqlFunc.IIF(x.AcknowledgedAt == null, 1, 0)), 0) }).SingleAsync();
            errors = new { today = counts.Today, pending = counts.Pending,
                canAcknowledge = await current.CanAsync("exception-logs:acknowledge"),
                trend = Enumerable.Range(0, days).Select(i => new { date = start.AddDays(i).ToString("yyyy-MM-dd"), count = trend.FirstOrDefault(x => x.Date.Date == start.AddDays(i))?.Count ?? 0 }), recent };
        }
        if (await current.CanAsync("operation-logs:read"))
        {
            var query = await permissions.ApplyAsync(connections.Tenant.Queryable<OperationLog>()
                .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.RequestPath != "/api/dashboard/alerts"));
            var slowQuery = query.Clone().Where(x => x.ElapsedMilliseconds >= threshold);
            var trend = await slowQuery.Clone().Where(x => x.CreatedAt >= start).GroupBy(x => x.CreatedAt.Date)
                .Select(x => new MonitoringDay { Date = x.CreatedAt.Date, Count = SqlFunc.AggregateCount(x.Id) }).ToListAsync();
            var routes = await slowQuery.Clone().Where(x => x.CreatedAt >= start).GroupBy(x => x.RequestPath)
                .Select(x => new SlowRoute { Path = x.RequestPath, Count = SqlFunc.AggregateCount(x.Id),
                    AverageMilliseconds = SqlFunc.AggregateAvg(x.ElapsedMilliseconds), MaxMilliseconds = SqlFunc.AggregateMax(x.ElapsedMilliseconds) })
                .OrderByDescending(x => x.Count).Take(10).ToListAsync();
            var todayQuery = query.Clone().Where(x => x.CreatedAt >= today);
            var counts = await todayQuery.Select(x => new { Total = SqlFunc.AggregateCount(x.Id),
                Slow = SqlFunc.IsNull(SqlFunc.AggregateSum(SqlFunc.IIF(x.ElapsedMilliseconds >= threshold, 1, 0)), 0) }).SingleAsync();
            var total = counts.Total;
            var count = counts.Slow;
            slow = new { today = count, total, rate = total == 0 ? 0 : Math.Round(100d * count / total, 2),
                trend = Enumerable.Range(0, days).Select(i => new { date = start.AddDays(i).ToString("yyyy-MM-dd"), count = trend.FirstOrDefault(x => x.Date.Date == start.AddDays(i))?.Count ?? 0 }), routes };
        }
        return new { errors, slow, threshold, days, sampledAt = DateTime.UtcNow };
    }
    /// <summary>
    /// 确认权限范围内的异常 原日志和链路信息继续保留
    /// </summary>
    /// <param name="id">异常记录主键</param>
    /// <returns>确认任务</returns>
    public async Task AcknowledgeAsync(long id)
    {
        await current.RequireAsync("exception-logs:read");
        await current.RequireAsync("exception-logs:acknowledge");
        var row = await exceptions.GetAsync(id) ?? throw new BusinessException("数据不存在或无权访问", HttpStatusCode.NotFound);
        if (row.AcknowledgedAt.HasValue) return;
        await connections.Catalog.Updateable<ExceptionLog>().SetColumns(x => new ExceptionLog
        { AcknowledgedAt = DateTime.UtcNow, AcknowledgedByUserId = current.Id })
            .Where(x => x.Id == row.Id && !x.IsDeleted && x.AcknowledgedAt == null).ExecuteCommandAsync();
    }
}
/// <summary>
/// 按 UTC 日期聚合的监控数量
/// </summary>
public sealed class MonitoringDay
{
    /// <summary>
    /// UTC 统计日期
    /// </summary>
    public DateTime Date { get; set; }
    /// <summary>
    /// 统计数量
    /// </summary>
    public int Count { get; set; }
}
/// <summary>
/// 慢接口耗时及调用数量
/// </summary>
public sealed class SlowRoute
{
    /// <summary>
    /// 请求接口路径
    /// </summary>
    public string Path { get; set; } = "";
    /// <summary>
    /// 统计数量
    /// </summary>
    public int Count { get; set; }
    /// <summary>
    /// 平均请求耗时 单位毫秒
    /// </summary>
    public double AverageMilliseconds { get; set; }
    /// <summary>
    /// 最大请求耗时 单位毫秒
    /// </summary>
    public long MaxMilliseconds { get; set; }
}
