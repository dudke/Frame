// 页面路由 /
using API.Common.Entities;
using API.Authentication.Entities;
using API.Common.Services;
using API.Domains.Dashboard.Entities;
using API.Domains.Logs.Entities;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.SystemManagement.Entities;
using API.Domains.Platform.Entities;
// 工作台统计 持久化边界
using API.Infrastructure;
using SqlSugar;
namespace API.Domains.Dashboard.Repositories;
/// <summary>
/// 工作台统计查询与原子计数 统计仅包含本次登录组织
/// </summary>
/// <param name="connections">请求连接</param>
/// <param name="context">组织上下文</param>
public sealed class DashboardRepository(DatabaseConnections connections, OrganizationContext context)
{
    /// <summary>
    /// 按当前实体或组织上下文取得数据库连接
    /// </summary>
    private SqlSugarClient db => connections.Tenant;
    /// <summary>
    /// 合并主库组织与成员计数 组织实体按主键定位
    /// </summary>
    /// <returns>组织和有效成员数量</returns>
    public async Task<(int Users, int Organizations)> CatalogCountsAsync()
    {
        var org = context.RequiredId;
        var row = await connections.Catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.Id == org)
            .Select(x => new { Users = SqlFunc.Subqueryable<User>().Where(u => !u.IsDeleted
                && SqlFunc.Subqueryable<OrganizationMember>().Where(m => !m.IsDeleted && m.OrganizationId == org && m.UserId == u.Id).Any()).Count() }).FirstAsync();
        return (row?.Users ?? 0, row is null ? 0 : 1);
    }
    /// <summary>
    /// 组织角色总数
    /// </summary>
    /// <returns>未删除角色数</returns>
    public Task<int> RolesAsync() => db.Queryable<Role>().Where(x => !x.IsDeleted && x.OrganizationId == context.RequiredId).CountAsync();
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
        => connections.Catalog.Queryable<LoginLog>().Where(x => !x.IsDeleted && x.RecordType == LoginLog.Login
                && x.OrganizationId == context.RequiredId && x.CreatedAt >= start && x.CreatedAt < end)
            .GroupBy(x => new { Day = x.CreatedAt.Date, x.ClientType }).OrderBy(x => x.CreatedAt.Date)
            .Select(x => new LoginTrendDay { Day = x.CreatedAt.Date, ClientType = x.ClientType,
                Successes = SqlFunc.AggregateSum(SqlFunc.IIF(x.IsSuccess, 1, 0)),
                Failures = SqlFunc.AggregateSum(SqlFunc.IIF(x.IsSuccess, 0, 1)) }).ToListAsync();
    /// <summary>
    /// 统计当前组织各端有效会话 不等同于实时在线
    /// </summary>
    /// <returns>客户端与会话数</returns>
    public Task<List<ClientSessionCount>> ClientSessionsAsync()
    {
        var now = DateTime.UtcNow;
        var org = context.RequiredId;
        return connections.Catalog.Queryable<AuthSession>().InnerJoin<User>((session, user) => session.UserId == user.Id)
            .Where((session, user) => !session.IsDeleted && session.ExpiresAt > now && session.OrganizationId == org
                && !user.IsDeleted && user.Enabled && (user.LockoutEnd == null || user.LockoutEnd <= now)
                && (user.IsAdministrator || SqlFunc.Subqueryable<OrganizationMember>()
                    .Where(member => !member.IsDeleted && member.Enabled && member.UserId == user.Id && member.OrganizationId == org).Any()))
            .GroupBy((session, user) => session.ClientType)
            .Select((session, user) => new ClientSessionCount { ClientType = session.ClientType, Sessions = SqlFunc.AggregateCount(session.Id) }).ToListAsync();
    }

}

/// <summary>
/// 登录日志按日聚合结果
/// </summary>
public sealed class LoginTrendDay
{
    /// <summary>
    /// 客户端类型 空值表示历史未区分
    /// </summary>
    public string ClientType { get; set; } = "";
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
/// <summary>
/// 当前组织按端分组的有效会话统计
/// </summary>
public sealed class ClientSessionCount
{
    /// <summary>
    /// 客户端类型
    /// </summary>
    public string ClientType { get; set; } = "";
    /// <summary>
    /// 有效会话数
    /// </summary>
    public int Sessions { get; set; }
}
