// 登录记录与操作审计 业务规则
using API.Entities;
using API.Repositories;
using API.Tools.Common;

namespace API.Services;
#region 日志查询与审计写入
/// <summary>
/// 日志查询服务 日志只读 查询遵守角色数据范围
/// </summary>
/// <param name="operations">操作日志仓储</param>
/// <param name="logins">登录日志仓储</param>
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

/// <summary>
/// 审计写入服务 与业务请求使用独立数据库作用域
/// </summary>
/// <param name="operations">操作日志仓储</param>
public sealed class AuditService(IRepository<OperationLog> operations)
{
    /// <summary>
    /// 补齐执行者组织并保存元数据 不采集请求正文 密码或令牌
    /// </summary>
    /// <param name="log">审计记录</param>
    /// <returns>保存任务</returns>
    public async Task WriteAsync(OperationLog log)
    {
        log.CreatedByUserId = log.UserId;
        await operations.InsertAsync(log);
    }
}
#endregion
