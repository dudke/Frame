using API.Domains.Configuration.Entities;
using API.Infrastructure;
namespace API.Domains.Configuration.Repositories;
/// <summary>
/// 主库平台注册配置持久化 不使用当前组织租户库
/// </summary>
/// <param name="factory">主库连接</param>
public sealed class RegistrationPolicyRepository(DatabaseFactory factory)
{
    /// <summary>
    /// 读取平台策略
    /// </summary>
    /// <returns>已保存策略或空值</returns>
    public async Task<RegistrationPolicy?> GetAsync()
    {
        using var db = factory.Create(factory.CatalogName);
        return await db.Queryable<RegistrationPolicy>().Where(x => x.Code == "platform" && !x.IsDeleted).FirstAsync();
    }
    /// <summary>
    /// 在平台配置锁内保存白名单字段
    /// </summary>
    /// <param name="input">服务端白名单配置</param>
    /// <param name="actor">平台操作人</param>
    /// <returns>保存任务</returns>
    public async Task SaveAsync(RegistrationPolicy input, long actor)
    {
        using var db = factory.Create(factory.CatalogName);
        await db.Ado.BeginTranAsync();
        try
        {
            await db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(hashtext('registration-policy'))");
            var row = await db.Queryable<RegistrationPolicy>().Where(x => x.Code == "platform" && !x.IsDeleted).FirstAsync() ?? new RegistrationPolicy();
            row.DemoRegistrationEnabled = input.DemoRegistrationEnabled; row.OrganizationApplicationsEnabled = input.OrganizationApplicationsEnabled;
            row.MiniProgramRegistrationEnabled = input.MiniProgramRegistrationEnabled; row.PublicWebUrl = input.PublicWebUrl;
            row.EmailCodeLifetimeSeconds = input.EmailCodeLifetimeSeconds; row.EmailResendSeconds = input.EmailResendSeconds; row.EmailMaxAttempts = input.EmailMaxAttempts;
            row.UpdatedAt = DateTime.UtcNow; row.UpdateByUserId = actor;
            if (await db.Queryable<RegistrationPolicy>().Where(x => x.Id == row.Id).AnyAsync()) await db.Updateable(row).ExecuteCommandAsync();
            else { row.CreatedByUserId = actor; await db.Insertable(row).ExecuteCommandAsync(); }
            await db.Ado.CommitTranAsync();
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }
}
