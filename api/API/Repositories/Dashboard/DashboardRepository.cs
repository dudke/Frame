// 工作台统计 持久化边界
using API.Entities;
using API.Infrastructure;
using API.Services;
using SqlSugar;
namespace API.Repositories;
/// <summary>
/// 工作台统计查询与原子计数 统计仅包含本次登录组织
/// </summary>
/// <param name="connections">请求连接</param>
/// <param name="context">组织上下文</param>
public sealed class DashboardRepository(DatabaseConnections connections, OrganizationContext context)
{
    private SqlSugarClient db => connections.Tenant;
    /// <summary>
    /// 请求结束后原子增加日计数 多实例不会覆盖已有计数
    /// </summary>
    /// <param name="organizationId">已验证请求组织</param>
    /// <param name="failed">是否失败</param>
    /// <returns>记录任务</returns>
    public async Task RecordAsync(long organizationId, bool failed)
    {
        await db.Ado.ExecuteCommandAsync("""
            INSERT INTO log_request_daily (id, organization_id, created_at, is_deleted, day, requests, failures)
            VALUES (@id, @organizationId, @now, false, @day, 1, @failures)
            ON CONFLICT (organization_id, day) DO UPDATE SET requests = log_request_daily.requests + 1,
                failures = log_request_daily.failures + EXCLUDED.failures
            """, new { id = SnowFlakeSingle.Instance.NextId(), organizationId, now = DateTime.UtcNow, day = DateTime.UtcNow.Date, failures = failed ? 1 : 0 });
    }
    /// <summary>
    /// 读取统计范围内未删除实体总数
    /// </summary>
    /// <typeparam name="T">实体类型</typeparam>
    /// <returns>记录数</returns>
    public Task<int> CountAsync<T>() where T : BaseEntity, new()
    {
        var org = context.RequiredId;
        return connections.For(typeof(T)).Queryable<T>().Where(x => !x.IsDeleted).Where(x => x.OrganizationId == org).CountAsync();
    }
    /// <summary>
    /// 读取日期范围中的访问汇总
    /// </summary>
    /// <param name="start">起始日期</param>
    /// <returns>按组织日聚合的数据</returns>
    public Task<List<RequestDaily>> TrendAsync(DateTime start)
    {
        var org = context.RequiredId;
        return db.Queryable<RequestDaily>().Where(x => !x.IsDeleted && x.Day >= start).Where(x => x.OrganizationId == org).ToListAsync();
    }
    /// <summary>
    /// 主库登录日志按 UTC 日期聚合 仅统计当前登录组织
    /// </summary>
    /// <param name="start">起始日期</param>
    /// <param name="end">不包含的结束日期</param>
    /// <returns>每日成功及失败登录次数</returns>
    public Task<List<LoginTrendDay>> LoginTrendAsync(DateTime start, DateTime end)
        => connections.Catalog.Ado.SqlQueryAsync<LoginTrendDay>("""
            SELECT (created_at AT TIME ZONE 'UTC')::date AS "Day",
                COUNT(*) FILTER (WHERE is_success)::int AS "Successes",
                COUNT(*) FILTER (WHERE NOT is_success)::int AS "Failures"
            FROM log_login_log
            WHERE NOT is_deleted AND organization_id = @organizationId AND created_at >= @start AND created_at < @end
            GROUP BY (created_at AT TIME ZONE 'UTC')::date
            ORDER BY "Day"
            """, new { organizationId = context.RequiredId, start, end });
}

/// <summary>
/// 登录日志按日聚合结果
/// </summary>
public sealed class LoginTrendDay
{
    /// <summary>
    /// UTC 统计日期
    /// </summary>
    public DateTime Day { get; set; }
    /// <summary>
    /// 成功登录次数
    /// </summary>
    public int Successes { get; set; }
    /// <summary>
    /// 失败登录次数
    /// </summary>
    public int Failures { get; set; }
}
