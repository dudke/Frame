using API.Entities;
using API.Infrastructure;
using API.Services;
using SqlSugar;
namespace API.Repositories;
/// <summary>
/// 组织语言与热更新参数仓储 使用持久化版本识别跨实例修改
/// </summary>
/// <param name="connections">请求内数据库连接</param>
/// <param name="organization">已授权目标组织</param>
public sealed class RuntimeSettingsRepository(DatabaseConnections connections, OrganizationContext organization)
{
    /// <summary>
    /// 读取组织运行参数版本
    /// </summary>
    /// <returns>版本字符串</returns>
    public async Task<string> VersionAsync() => (await connections.Tenant.Queryable<SystemConfig>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Code == "runtime:revision")
        .FirstAsync())?.Value ?? "0";
    /// <summary>
    /// 读取组织覆盖参数
    /// </summary>
    /// <returns>参数记录</returns>
    public Task<List<SystemConfig>> SettingsAsync() => connections.Tenant.Queryable<SystemConfig>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Code.StartsWith("runtime:") && x.Code != "runtime:revision").ToListAsync();
    /// <summary>
    /// 读取组织语言覆盖 包括停用项供维护页面使用
    /// </summary>
    /// <returns>语言记录</returns>
    public Task<List<LanguageResource>> LanguagesAsync() => connections.Tenant.Queryable<LanguageResource>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).ToListAsync();
    /// <summary>
    /// 按稳定键和语言原子保存覆盖
    /// </summary>
    /// <param name="row">服务端构造的记录</param>
    /// <returns>写入任务</returns>
    public Task SaveLanguageAsync(LanguageResource row) => connections.Tenant.Ado.ExecuteCommandAsync("""
        INSERT INTO sys_language_resource (id,created_at,created_by_user_id,is_deleted,organization_id,code,module,culture,source,value,enabled)
        VALUES (@Id,@CreatedAt,@CreatedByUserId,false,@OrganizationId,@Code,@Module,@Culture,@Source,@Value,@Enabled)
        ON CONFLICT (code,culture) DO UPDATE SET module=EXCLUDED.module,source=EXCLUDED.source,value=EXCLUDED.value,
          enabled=EXCLUDED.enabled,is_deleted=false,updated_at=EXCLUDED.created_at,update_by_user_id=EXCLUDED.created_by_user_id
        """, new { row.Id, row.CreatedAt, row.CreatedByUserId, row.OrganizationId, row.Code, row.Module, row.Culture, row.Source, row.Value, row.Enabled });
    /// <summary>
    /// 软删除覆盖 保留内置回退与编码
    /// </summary>
    /// <param name="code">稳定文案键</param>
    /// <param name="culture">语言编码</param>
    /// <param name="actor">操作账号</param>
    /// <returns>写入任务</returns>
    public Task DeleteLanguageAsync(string code, string culture, long actor) => connections.Tenant.Updateable<LanguageResource>()
        .SetColumns(x => new LanguageResource { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
        .Where(x => x.OrganizationId == organization.RequiredId && x.Code == code && x.Culture == culture && !x.IsDeleted).ExecuteCommandAsync();
    /// <summary>
    /// 仅删除热更新白名单的组织覆盖 保留服务配置默认值
    /// </summary>
    /// <param name="codes">允许删除的参数编码</param>
    /// <param name="actor">操作账号</param>
    /// <returns>恢复任务</returns>
    public Task DeleteSettingsAsync(string[] codes, long actor) => connections.Tenant.Updateable<SystemConfig>()
        .SetColumns(x => new SystemConfig { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
        .Where(x => x.OrganizationId == organization.RequiredId && codes.Contains(x.Code) && !x.IsDeleted).ExecuteCommandAsync();
    /// <summary>
    /// 同事务更新版本 使所有实例在下一请求重新加载缓存
    /// </summary>
    /// <param name="actor">操作账号</param>
    /// <returns>写入任务</returns>
    public Task TouchAsync(long actor) => connections.Tenant.Ado.ExecuteCommandAsync("""
        INSERT INTO sys_config (id,created_at,created_by_user_id,is_deleted,organization_id,code,name,value,remark)
        VALUES (@Id,@Now,@Actor,false,@OrganizationId,'runtime:revision','运行参数版本',@Version,'内部版本')
        ON CONFLICT (code) DO UPDATE SET value=EXCLUDED.value,is_deleted=false,updated_at=EXCLUDED.created_at,update_by_user_id=EXCLUDED.created_by_user_id
        """, new { Id = SnowFlakeSingle.Instance.NextId(), Now = DateTime.UtcNow, Actor = actor,
            OrganizationId = organization.RequiredId, Version = SnowFlakeSingle.Instance.NextId().ToString() });
}
