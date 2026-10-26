// 页面路由 /logs/login-logs
// 页面路由 /logs/operation-logs
using API.Common.Repositories;
using API.Common.Services;
using API.Domains.Logs.Entities;
using API.Domains.Logs.Repositories;
using API.Domains.Platform.Entities;
// 登录记录与操作审计 业务规则
using API.Tools.Common;

namespace API.Domains.Logs.Services;
#region 日志查询与审计写入
/// <summary>
/// 日志查询服务 日志只读 查询遵守角色数据范围
/// </summary>
/// <param name="operations">操作日志仓储</param>
/// <param name="logins">登录日志仓储</param>
/// <param name="organization">目标组织上下文</param>
/// <param name="crossOrganization">跨组织日志仓储</param>
public sealed class LogService(IRepository<OperationLog> operations, IRepository<LoginLog> logins,
    OrganizationContext organization, CrossOrganizationLogRepository crossOrganization)
{
    /// <summary>
    /// 分页查询操作审计
    /// </summary>
    /// <param name="input">分页入参</param>
    /// <returns>操作日志分页</returns>
    public async Task<PageResponse<OperationLog>> OperationsAsync(PageQuery input)
        => organization.AllOrganizationIds is null ? await operations.PageAsync(input) : await crossOrganization.PageAsync(input);
    /// <summary>
    /// 分页查询登录记录
    /// </summary>
    /// <param name="input">分页入参</param>
    /// <returns>登录日志分页</returns>
    public async Task<PageResponse<LoginLog>> LoginsAsync(PageQuery input) => await logins.PageAsync(input);
}

#endregion
