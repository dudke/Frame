// 页面路由 /configuration/system-config
using API.Authentication.Services;
using API.Common.Repositories;
using API.Common.Services;
using API.Domains.Configuration.Dtos;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Repositories;
using API.Domains.Platform.Entities;
using API.Tools.Common;
using API.Infrastructure;
using Microsoft.Extensions.Caching.Memory;
using System.Globalization;
namespace API.Domains.Configuration.Services;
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
/// <param name="reads">组织业务读取缓存。</param>
public sealed class RuntimeSettingsService(RuntimeSettingsRepository repository, InfrastructureRepository infrastructure,
    SystemInfrastructureService audit, OrganizationContext organization, CurrentUser current, DatabaseUnitOfWork unit,
    IConfiguration configuration, FrameworkOptions options, IMemoryCache cache, ILogger<RuntimeSettingsService> logger, ReadCache reads)
{
    /// <summary>
    /// 同一版本下不可变的组织资源快照
    /// </summary>
    /// <param name="Version">资源版本标识</param>
    /// <param name="Settings">整理及验证后的运行参数</param>
    /// <param name="UsingDefaults">是否整体回退默认参数</param>
    /// <param name="Overrides">后端语言索引</param>
    /// <param name="Frontend">前端语言索引</param>
    /// <param name="Aliases">源文案索引</param>
    private sealed record Snapshot(string Version, FrameworkOptions Settings, bool UsingDefaults,
        Dictionary<string, Dictionary<string, string>> Overrides, Dictionary<string, Dictionary<string, string>> Frontend, Dictionary<string, string> Aliases);
    /// <summary>
    /// 请求参数复制使用的属性集合 不包含组织认证缓存
    /// </summary>
    private static readonly System.Reflection.PropertyInfo[] Properties = typeof(FrameworkOptions).GetProperties();
    /// <summary>
    /// 当前组织是否因无效覆盖而使用默认运行参数
    /// </summary>
    private bool usingDefaults;
    /// <summary>
    /// 已授权组织请求加载快照并覆盖请求内参数
    /// </summary>
    /// <param name="http">当前请求</param>
    /// <returns>加载任务</returns>
    public async Task ApplyAsync(HttpContext http)
    {
        // 账号与个人空间使用平台默认参数 组织热参数不能改变个人文件和数据操作规则
        if(http.Request.Path == "/hubs/chat" || http.Request.Path == "/hubs/chat/negotiate" || http.Request.Path.StartsWithSegments("/api/games") || http.Request.Path.StartsWithSegments("/api/personal") || http.Request.Path.StartsWithSegments("/api/auth"))return;
        if (organization.Id is null || organization.AllOrganizationIds is not null) return;
        var version = await repository.VersionAsync();
        http.Response.Headers["X-Runtime-Version"] = version;
        http.Response.Headers["X-Runtime-Organization"] = organization.RequiredId.ToString();
        var key = $"runtime:{organization.DatabaseName}:{organization.RequiredId}";
        if (!cache.TryGetValue<Snapshot>(key, out var snapshot) || snapshot?.Version != version)
        {
            var languages = await reads.GetAsync($"languages:{organization.DatabaseName}:{organization.RequiredId}",
                new { version }, TimeSpan.FromMinutes(10), repository.LanguagesAsync);
            snapshot = BuildSnapshot(version, await repository.SettingsAsync(), languages);
            cache.Set(key, snapshot, TimeSpan.FromMinutes(10));
        }
        if (snapshot is null) return;
        usingDefaults = snapshot.UsingDefaults;
        // 仅复制组织热参数 平台密码与锁定规则始终保留本次认证读取的值
        foreach (var item in RuntimeSettingCatalog.Definitions)
        {
            var property = typeof(FrameworkOptions).GetProperty(item.Property)!;
            property.SetValue(options, property.GetValue(snapshot.Settings));
        }
        http.Items[ApiMessages.OverrideItemKey] = snapshot.Overrides;
        http.Items[ApiMessages.FrontendItemKey] = snapshot.Frontend;
        http.Items[ApiMessages.AliasItemKey] = snapshot.Aliases;
    }
    /// <summary>
    /// 每个组织版本只整理一次参数和双端翻译 快照不保存认证结果
    /// </summary>
    /// <param name="version">持久化资源版本</param>
    /// <param name="settings">参数覆盖</param>
    /// <param name="languages">语言覆盖</param>
    /// <returns>只读使用的版本快照</returns>
    private Snapshot BuildSnapshot(string version, List<SystemConfig> settings, List<LanguageResource> languages)
    {
        var candidate = new FrameworkOptions();
        foreach (var property in Properties) property.SetValue(candidate, property.GetValue(options));
        var defaults = false;
        try
        {
            Apply(candidate, settings.ToDictionary(x => x.Code, x => x.Value));
        }
        catch (BusinessException error)
        {
            defaults = true;
            foreach (var property in Properties) property.SetValue(candidate, property.GetValue(options));
            logger.LogWarning(error, "组织运行参数无效 使用配置文件默认值 OrganizationId={OrganizationId}", organization.RequiredId);
        }
        var enabled = languages.Where(x => x.Enabled).ToArray();
        var overrides = enabled
            .GroupBy(x => x.Code).ToDictionary(g => g.Key, g =>
            {
                var values = g.ToDictionary(x => x.Culture, x => x.Value);
                if (!values.ContainsKey("zh-CN") && g.First().Source.Length > 0) values["zh-CN"] = g.First().Source;
                return values;
            });
        var frontend = new Dictionary<string, Dictionary<string, string>>();
        foreach (var row in enabled)
        {
            if (!frontend.TryGetValue(row.Culture, out var culture)) frontend[row.Culture] = culture = [];
            culture[row.Code] = row.Value;
            if (row.Source.Length == 0) continue;
            culture[row.Source] = row.Value;
            if (!frontend.TryGetValue("zh-CN", out var chinese)) frontend["zh-CN"] = chinese = [];
            chinese.TryAdd(row.Code, row.Source);
        }
        var aliases = enabled.Where(x => x.Source.Length > 0)
            .GroupBy(x => x.Source).ToDictionary(g => g.Key, g => g.First().Code);
        return new(version, candidate, defaults, overrides, frontend, aliases);
    }
    /// <summary>
    /// 列出白名单参数与启动默认值 不暴露任意配置内容
    /// </summary>
    /// <returns>组织参数</returns>
    public async Task<RuntimeSettingItem[]> ListAsync()
    {
        var values = (await repository.SettingsAsync()).ToDictionary(x => x.Code, x => x.Value);
        return RuntimeSettingCatalog.Definitions.Select(x => new RuntimeSettingItem(x.Code, x.Name,
            values.GetValueOrDefault(x.Code) ?? (configuration.GetValue<int>("Framework:" + x.Property) / x.Scale).ToString(CultureInfo.InvariantCulture),
            (configuration.GetValue<int>("Framework:" + x.Property) / x.Scale).ToString(CultureInfo.InvariantCulture),
            x.Minimum, x.Property == "MaxUploadBytes" ? Math.Min(x.Maximum, configuration.GetValue<int>("Framework:MaxUploadBytes") / x.Scale) : x.Maximum,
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
    /// 将白名单配置应用到运行参数 容量从 MB 转为字节后验证组合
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
            typeof(FrameworkOptions).GetProperty(item.Property)!.SetValue(target, checked(value * item.Scale));
        }
        try { RuntimeSettingCatalog.Validate(target, configuration.GetValue<int>("Framework:MaxUploadBytes")); }
        catch (InvalidOperationException) { throw new BusinessException("参数组合无效 请检查树节点与分页上限以及上传与解压上限"); }
    }
}
