// 页面路由 /configuration/system-config
using API.Domains.Configuration.Entities;
using API.Infrastructure;
using API.Common.Repositories;
namespace API.Domains.Configuration.Repositories;
/// <summary>
/// 平台账号策略仓储 仅访问共享主库
/// </summary>
/// <param name="connections">请求内数据库连接</param>
/// <param name="unit">主库策略事务</param>
public sealed class SecurityPolicyRepository(DatabaseConnections connections, DatabaseUnitOfWork unit)
{
    /// <summary>
    /// 读取平台账号策略
    /// </summary>
    /// <returns>策略或空值</returns>
    public Task<SecurityPolicy?> GetAsync() => connections.Catalog.Queryable<SecurityPolicy>()
        .Where(x => x.Code == "platform" && !x.IsDeleted).FirstAsync()!;
    /// <summary>
    /// 原子保存平台策略并维护审计字段
    /// </summary>
    /// <param name="row">服务端构造的策略</param>
    /// <returns>写入任务</returns>
    public Task SaveAsync(SecurityPolicy row) => unit.SaveAsync(row, row.Code,
        x => x.Code == row.Code,
        x => new { x.PasswordMinLength, x.PasswordMaxLength, x.LockoutAttempts, x.LockoutMinutes,
            x.RequireDigit, x.RequireUppercase, x.RequireLowercase, x.RequireNonAlphanumeric,
            x.IsDeleted, x.UpdatedAt, x.UpdateByUserId });
}