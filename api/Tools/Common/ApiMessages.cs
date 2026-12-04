using System.Globalization;
using System.Text.Json;
namespace API.Tools.Common;
/// <summary>
/// API 文案优先读取已授权组织覆盖 内置模块资源作为默认回退
/// </summary>
public static class ApiMessages
{
    /// <summary>
    /// 请求内后端翻译快照键
    /// </summary>
    public const string OverrideItemKey = "frame:language-resources";
    /// <summary>
    /// 请求内前端翻译快照键
    /// </summary>
    public const string FrontendItemKey = "frame:frontend-language-resources";
    /// <summary>
    /// 组织自定义中文模板到资源键的映射
    /// </summary>
    public const string AliasItemKey = "frame:language-source-aliases";
    /// <summary>
    /// 取得当前请求的组织和语言上下文
    /// </summary>
    private static IHttpContextAccessor? contextAccessor;
    /// <summary>
    /// 内置资源所属模块索引
    /// </summary>
    private static readonly Dictionary<string, string> Modules = new(StringComparer.Ordinal);
    /// <summary>
    /// 已加载的内置语言资源 按稳定键索引
    /// </summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Resources = Load();
    /// <summary>
    /// 中文源文案到稳定资源键的反向索引
    /// </summary>
    private static readonly Dictionary<string, string> SourceKeys = Resources.ToDictionary(x => x.Value["zh-CN"], x => x.Key, StringComparer.Ordinal);
    /// <summary>
    /// 连接请求上下文 非 HTTP 调用仍使用内置回退
    /// </summary>
    /// <param name="accessor">框架请求上下文访问器</param>
    public static void Configure(IHttpContextAccessor accessor) => contextAccessor = accessor;
    /// <summary>
    /// 加载按功能模块拆分的嵌入词典 重复键阻止启动
    /// </summary>
    /// <returns>以稳定键索引的默认文案</returns>
    private static Dictionary<string, Dictionary<string, string>> Load()
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        var assembly = typeof(ApiMessages).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(x => x.StartsWith("API.Localization.", StringComparison.Ordinal) && x.EndsWith(".json", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            var values = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream)
                ?? throw new InvalidOperationException("API message resource is invalid: " + name);
            var module = name["API.Localization.".Length..^".json".Length];
            foreach (var pair in values)
            {
                result.Add(pair.Key, pair.Value);
                Modules.Add(pair.Key, module);
            }
        }
        if (result.Count == 0) throw new InvalidOperationException("API message resources are missing");
        return result;
    }
    /// <summary>
    /// 获取维护页所需的默认文案定义
    /// </summary>
    /// <returns>模块和语言默认值</returns>
    public static IEnumerable<ApiMessageDefinition> Definitions() => Resources.Select(x => new ApiMessageDefinition(x.Key, Modules[x.Key], x.Value));
    /// <summary>
    /// 获取稳定文案键 兼容既有中文调用
    /// </summary>
    /// <param name="message">稳定键或中文文案</param>
    /// <returns>已知文案键或空值</returns>
    public static string? Key(string message) => Resources.ContainsKey(message) || Overrides()?.ContainsKey(message) == true
        ? message : SourceKeys.GetValueOrDefault(message)
            ?? (contextAccessor?.HttpContext?.Items[AliasItemKey] as Dictionary<string, string>)?.GetValueOrDefault(message);
    /// <summary>
    /// 按当前请求读取组织文案快照
    /// </summary>
    /// <returns>语言覆盖或空值</returns>
    private static Dictionary<string, Dictionary<string, string>>? Overrides()
        => contextAccessor?.HttpContext?.Items[OverrideItemKey] as Dictionary<string, Dictionary<string, string>>;
    /// <summary>
    /// 翻译系统模板 参数只格式化 不翻译业务数据
    /// </summary>
    /// <param name="message">文案键或兼容中文文案</param>
    /// <param name="parameters">占位符参数</param>
    /// <param name="culture">语言 默认使用请求语言</param>
    /// <returns>格式化文案</returns>
    public static string Text(string message, IReadOnlyList<object?>? parameters = null, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentUICulture;
        var key = Key(message);
        var language = culture.TwoLetterISOLanguageName switch { "en" => "en-US", "vi" => "vi-VN", _ => "zh-CN" };
        // 未翻译的文案回退中文，仍允许组织提供对应语言的覆盖。
        var fallback = key is not null && Resources.TryGetValue(key, out var resource)
            ? resource.GetValueOrDefault(language) ?? resource["zh-CN"] : message;
        var template = fallback;
        var overrides = Overrides();
        if (key is not null && overrides is not null && overrides.TryGetValue(key, out var values))
            template = values.GetValueOrDefault(language) ?? (Resources.ContainsKey(key) ? fallback : values.GetValueOrDefault("zh-CN") ?? fallback);
        return parameters is { Count: > 0 } ? string.Format(culture, template, parameters.ToArray()) : template;
    }

    /// <summary>
    /// 获取跨语言导入可识别的内置和当前组织文案
    /// </summary>
    /// <param name="message">元数据说明或资源键</param>
    /// <returns>所有支持语言的别名</returns>
    public static IEnumerable<string> Aliases(string message)
    {
        yield return message;
        var key = Key(message);
        if (key is null) yield break;
        if (Resources.TryGetValue(key, out var defaults))
            foreach (var value in defaults.Values) yield return value;
        if (Overrides()?.TryGetValue(key, out var overrides) == true)
            foreach (var value in overrides.Values) yield return value;
    }
}
/// <summary>
/// 默认语言资源定义
/// </summary>
/// <param name="Code">配置编码</param>
/// <param name="Module">模块编码</param>
/// <param name="Values">各语言显示值</param>
public sealed record ApiMessageDefinition(string Code, string Module, IReadOnlyDictionary<string, string> Values);
