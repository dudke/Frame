using API.Domains.Platform.Entities;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using API.Tools.Common;
namespace API.Authentication.Repositories;
/// <summary>
/// 演示组织注册只能加入部署指定的有效组织 并只授予个人空间角色
/// </summary>
/// <param name="factory">主库和租户库工厂</param>
/// <param name="configuration">演示组织配置</param>
/// <param name="logger">跨库角色关联补偿失败日志</param>
public sealed class PublicRegistrationRepository(DatabaseFactory factory, IConfiguration configuration, ILogger<PublicRegistrationRepository> logger)
{
    // 注册只关联已配置的普通角色，不在注册或登录时重建角色、恢复被撤销的菜单权限。
    private const string RegistrationRoleCode = "mini-program-user";
    /// <summary>
    /// 读取唯一演示组织 不接受客户端组织参数
    /// </summary>
    /// <returns>有效演示组织</returns>
    public async Task<Organization> DemoAsync()
    {
        using var db = factory.Create(factory.CatalogName);
        var code = configuration["Bootstrap:DefaultOrganizationCode"] ?? "demo";
        return await db.Queryable<Organization>().Where(x => x.Code == code && !x.IsDeleted && x.Enabled && x.IsReady).FirstAsync()
            ?? throw new BusinessException("演示组织暂不可用");
    }
    /// <summary>
    /// 创建普通账号、演示组织成员及小程序用户角色关联
    /// </summary>
    /// <param name="user">已经校验的账号</param>
    /// <returns>注册组织标识</returns>
    public async Task<long> CreateAsync(User user)
    {
        var org = await DemoAsync();
        using var db = factory.Create(factory.CatalogName);
        using var tenant = factory.Create(org.DatabaseName);
        UserRole? assignment = null;
        await db.Ado.BeginTranAsync();
        try
        {
            // 与角色维护共用主库管理锁，防止校验后角色被并发停用或删除。
            await DatabaseFactory.LockTransactionAsync(db, "management:" + org.Id);
            await db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(hashtext(@key))", new { key = "register-phone:" + user.Phone });
            var role = await tenant.Queryable<Role>().Where(x => x.OrganizationId == org.Id
                && x.Code == RegistrationRoleCode && !x.IsDeleted && x.Enabled).FirstAsync()
                ?? throw new BusinessException("注册默认角色“小程序用户”未配置或已停用，请联系管理员");
            if (await db.Queryable<User>().Where(x => x.NormalizedUserName == user.NormalizedUserName).AnyAsync()) throw new BusinessException("登录账号已存在");
            if (await db.Queryable<User>().Where(x => !x.IsDeleted && x.PhoneVerified && x.Phone == user.Phone).AnyAsync()) throw new BusinessException("手机号已注册 请直接登录或绑定已有账号");
            user.IsAdministrator = false; user.OrganizationId = null;
            await db.Insertable(user).ExecuteCommandAsync();
            await db.Insertable(new OrganizationMember { UserId = user.Id, UserName = user.UserName, OrganizationId = org.Id, CreatedByUserId = user.Id }).ExecuteCommandAsync();
            // 角色在组织库、账号在主库：先保存角色关联，再提交账号，避免注册成功却没有角色。
            // 主库提交前账号不可见；若失败，只补偿本次新增且没有对应账号的关联。
            assignment = new UserRole { UserId = user.Id, RoleId = role.Id, OrganizationId = org.Id, CreatedByUserId = user.Id };
            await tenant.Insertable(assignment).ExecuteCommandAsync();
            await db.Ado.CommitTranAsync();
            return org.Id;
        }
        catch
        {
            try { await db.Ado.RollbackTranAsync(); }
            catch (Exception rollbackError) { logger.LogError(rollbackError, "注册主库事务回滚失败 {UserId}", user.Id); }
            if (assignment is not null)
            {
                try
                {
                    // 提交响应丢失时先用新连接确认，不撤销实际上已成功注册账号的角色。
                    using var catalog = factory.Create(factory.CatalogName);
                    if (!await catalog.Queryable<User>().Where(x => x.Id == user.Id).AnyAsync())
                        await tenant.Updateable<UserRole>().SetColumns(x => new UserRole { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = user.Id })
                            .Where(x => x.Id == assignment.Id && x.UserId == user.Id && x.OrganizationId == org.Id && !x.IsDeleted).ExecuteCommandAsync();
                }
                catch (Exception cleanupError) { logger.LogError(cleanupError, "注册失败后角色关联待核对 {UserId} {AssignmentId}", user.Id, assignment.Id); }
            }
            throw;
        }
    }
}
