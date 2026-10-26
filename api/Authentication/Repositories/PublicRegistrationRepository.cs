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
public sealed class PublicRegistrationRepository(DatabaseFactory factory, IConfiguration configuration)
{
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
    /// 主库事务内创建普通账号并关联演示组织
    /// </summary>
    /// <param name="user">已经校验的账号</param>
    /// <returns>注册组织标识</returns>
    public async Task<long> CreateAsync(User user)
    {
        var org = await DemoAsync();
        using var db = factory.Create(factory.CatalogName);
        await db.Ado.BeginTranAsync();
        try
        {
            await db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(hashtext(@key))", new { key = "register-phone:" + user.Phone });
            if (await db.Queryable<User>().Where(x => x.NormalizedUserName == user.NormalizedUserName).AnyAsync()) throw new BusinessException("登录账号已存在");
            if (await db.Queryable<User>().Where(x => !x.IsDeleted && x.PhoneVerified && x.Phone == user.Phone).AnyAsync()) throw new BusinessException("手机号已注册 请直接登录或绑定已有账号");
            user.IsAdministrator = false; user.OrganizationId = null;
            await db.Insertable(user).ExecuteCommandAsync();
            await db.Insertable(new OrganizationMember { UserId = user.Id, UserName = user.UserName, OrganizationId = org.Id, CreatedByUserId = user.Id }).ExecuteCommandAsync();
            await API.Domains.Personal.Repositories.PersonalAuthorizationRepository.AssignBasicAsync(db, user.Id);
            await db.Ado.CommitTranAsync();
            return org.Id;
        }
        catch
        {
            await db.Ado.RollbackTranAsync();
            throw;
        }
    }
}
