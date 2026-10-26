// 页面路由 /configuration/system-config
using API.Common.Services;
using API.Common.Repositories;
using API.Domains.Configuration.Entities;
using API.Domains.Platform.Entities;
using API.Infrastructure;
using SqlSugar;
namespace API.Domains.Configuration.Repositories;
/// <summary>
/// 组织语言与热更新参数仓储 使用持久化版本识别跨实例修改
/// </summary>
/// <param name="connections">请求内数据库连接</param>
/// <param name="organization">已授权目标组织</param>
/// <param name="unit">运行资源事务</param>
public sealed class RuntimeSettingsRepository(DatabaseConnections connections, OrganizationContext organization, DatabaseUnitOfWork unit)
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
    public Task SaveLanguageAsync(LanguageResource row) => unit.SaveAsync(row, row.Code + ":" + row.Culture,
        x => x.OrganizationId == organization.RequiredId && x.Code == row.Code && x.Culture == row.Culture,
        x => new { x.Module, x.Source, x.Value, x.Enabled, x.IsDeleted, x.UpdatedAt, x.UpdateByUserId });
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
    public Task TouchAsync(long actor) => unit.SaveAsync(new SystemConfig { Code = "runtime:revision", Name = "运行参数版本",
        Value = SnowFlakeSingle.Instance.NextId().ToString(), Remark = "内部版本", OrganizationId = organization.RequiredId, CreatedByUserId = actor },
        "runtime:revision", x => x.OrganizationId == organization.RequiredId && x.Code == "runtime:revision",
        x => new { x.Value, x.IsDeleted, x.UpdatedAt, x.UpdateByUserId });
}