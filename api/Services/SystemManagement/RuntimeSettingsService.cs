using API.Dtos;
using API.Entities;
using API.Repositories;
using API.Tools.Common;
using Microsoft.Extensions.Caching.Memory;
using System.Globalization;
namespace API.Services;
/// <summary>
/// 请求内应用组织参数 通过持久化版本避免多实例缓存不一致
/// </summary>
/// <param name="repository">运行资源仓储</param>
/// <param name="infrastructure">配置写入仓储</param>
/// <param name="audit">业务审计服务</param>
/// <param name="organization">目标组织上下文</param>
/// <param name="current">当前账号</param>
/// <param name="unit">事务边界</param>
/// <param name="configuration">启动默认配置</param>
/// <param name="options">请求内参数对象</param>
/// <param name="cache">实例内资源缓存</param>
/// <param name="logger">参数回退日志</param>
public sealed class RuntimeSettingsService(RuntimeSettingsRepository repository, InfrastructureRepository infrastructure,
    SystemInfrastructureService audit, OrganizationContext organization, CurrentUser current, DatabaseUnitOfWork unit,
    IConfiguration configuration, FrameworkOptions options, IMemoryCache cache, ILogger<RuntimeSettingsService> logger)
{
    /// <summary>
    /// 同一版本下不可变的组织资源快照
    /// </summary>
    private sealed record Snapshot(string Version, List<SystemConfig> Settings, List<LanguageResource> Languages);
    private bool usingDefaults;
    /// <summary>
    /// 已授权组织请求加载快照并覆盖请求内参数
    /// </summary>
    /// <param name="http">当前请求</param>
    /// <returns>加载任务</returns>
    public async Task ApplyAsync(HttpContext http)
    {
        if (organization.Id is null || organization.AllOrganizationIds is not null) return;
        var version = await repository.VersionAsync();
        http.Response.Headers["X-Runtime-Version"] = version;
        http.Response.Headers["X-Runtime-Organization"] = organization.RequiredId.ToString();
        var key = $"runtime:{organization.DatabaseName}:{organization.RequiredId}";
        if (!cache.TryGetValue<Snapshot>(key, out var snapshot) || snapshot?.Version != version)
        {
            snapshot = new Snapshot(version, await repository.SettingsAsync(), await repository.LanguagesAsync());
            cache.Set(key, snapshot, TimeSpan.FromMinutes(10));
        }
        if (snapshot is null) return;
        // 先验证独立候选对象 旧覆盖与新默认值不兼容时回退整组参数 维护接口仍可访问
        var candidate = new FrameworkOptions();
        foreach (var property in typeof(FrameworkOptions).GetProperties()) property.SetValue(candidate, property.GetValue(options));
        try
        {
            Apply(candidate, snapshot.Settings.ToDictionary(x => x.Code, x => x.Value));
            foreach (var property in typeof(FrameworkOptions).GetProperties()) property.SetValue(options, property.GetValue(candidate));
        }
        catch (BusinessException error)
        {
            usingDefaults = true;
            logger.LogWarning(error, "组织运行参数无效 使用配置文件默认值 OrganizationId={OrganizationId}", organization.RequiredId);
        }
        http.Items[ApiMessages.OverrideItemKey] = snapshot.Languages.Where(x => x.Enabled)
            .GroupBy(x => x.Code).ToDictionary(g => g.Key, g =>
            {
                var values = g.ToDictionary(x => x.Culture, x => x.Value);
                if (!values.ContainsKey("zh-CN") && g.First().Source.Length > 0) values["zh-CN"] = g.First().Source;
                return values;
            });
        http.Items[ApiMessages.FrontendItemKey] = snapshot.Languages.Where(x => x.Enabled).ToArray();
        http.Items[ApiMessages.AliasItemKey] = snapshot.Languages.Where(x => x.Enabled && x.Source.Length > 0)
            .GroupBy(x => x.Source).ToDictionary(g => g.Key, g => g.First().Code);
    }
    /// <summary>
    /// 列出白名单参数与启动默认值 不暴露任意配置内容
    /// </summary>
    /// <returns>组织参数</returns>
    public async Task<RuntimeSettingItem[]> ListAsync()
    {
        var values = (await repository.SettingsAsync()).ToDictionary(x => x.Code, x => x.Value);
        return RuntimeSettingCatalog.Definitions.Select(x => new RuntimeSettingItem(x.Code, x.Name,
            values.GetValueOrDefault(x.Code) ?? configuration["Framework:" + x.Property]!, configuration["Framework:" + x.Property]!,
            x.Minimum, x.Property == "MaxUploadBytes" ? configuration.GetValue<int>("Framework:MaxUploadBytes") : x.Maximum,
            x.Unit, x.Description, "organization", usingDefaults)).ToArray();
    }
    /// <summary>
    /// 批量保存组织参数 完整验证后同事务更新版本和审计
    /// </summary>
    /// <param name="values">白名单参数值</param>
    /// <returns>保存任务</returns>
    public Task SaveAsync(Dictionary<string, string> values) => unit.ExecuteAsync(async () =>
    {
        if (values.Count == 0 || values.Count > RuntimeSettingCatalog.Definitions.Length
            || values.Keys.Any(key => !RuntimeSettingCatalog.Definitions.Any(x => x.Code == key)))
            throw new BusinessException("包含不支持热更新的配置项");
        var all = (await repository.SettingsAsync()).ToDictionary(x => x.Code, x => x.Value);
        foreach (var pair in values) all[pair.Key] = pair.Value;
        var candidate = configuration.GetSection("Framework").Get<FrameworkOptions>()!;
        Apply(candidate, all);
        foreach (var pair in values)
        {
            var item = RuntimeSettingCatalog.Definitions.Single(x => x.Code == pair.Key);
            await infrastructure.SaveConfigAsync(new SystemConfig { Code = item.Code, Name = item.Name,
                Value = pair.Value, Remark = item.Description, OrganizationId = current.OrganizationId, CreatedByUserId = current.Id });
        }
        await repository.TouchAsync(current.Id);
        await audit.AuditAsync("runtime-settings:save", "organization");
        return true;
    }, "infrastructure-data:" + current.OrganizationId);
    /// <summary>
    /// 恢复配置文件默认值 只软删除组织覆盖并刷新持久化版本
    /// </summary>
    /// <returns>恢复任务</returns>
    public Task ResetAsync() => unit.ExecuteAsync(async () =>
    {
        await repository.DeleteSettingsAsync(RuntimeSettingCatalog.Definitions.Select(x => x.Code).ToArray(), current.Id);
        await repository.TouchAsync(current.Id);
        await audit.AuditAsync("runtime-settings:reset", "organization");
        return true;
    }, "infrastructure-data:" + current.OrganizationId);
    /// <summary>
    /// 把白名单整数覆盖到独立参数对象并验证组合
    /// </summary>
    /// <param name="target">请求或候选参数</param>
    /// <param name="values">数据库覆盖值</param>
    private void Apply(FrameworkOptions target, Dictionary<string, string> values)
    {
        foreach (var item in RuntimeSettingCatalog.Definitions)
        {
            if (!values.TryGetValue(item.Code, out var text)) continue;
            if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                || value < item.Minimum || value > item.Maximum) throw new BusinessException("参数 {0} 超出允许范围", HttpStatusCode.BadRequest, item.Name);
            typeof(FrameworkOptions).GetProperty(item.Property)!.SetValue(target, value);
        }
        try { RuntimeSettingCatalog.Validate(target, configuration.GetValue<int>("Framework:MaxUploadBytes")); }
        catch (InvalidOperationException) { throw new BusinessException("参数组合无效 请检查树节点与分页上限以及上传与解压上限"); }
    }
}
