// 页面路由 /configuration/language-resources
using System.ComponentModel.DataAnnotations;
namespace API.Domains.Configuration.Dtos;

/// <summary>
/// 语言资源写入参数 组织和审计字段由服务端维护
/// </summary>
public sealed class LanguageResourceInput
{
    /// <summary>
    /// 所属功能模块
    /// </summary>
    [Required, StringLength(100)] public string Module { get; set; } = "";
    /// <summary>
    /// 源界面文案
    /// </summary>
    [Required(AllowEmptyStrings = true), StringLength(4000)] public string Source { get; set; } = "";
    /// <summary>
    /// 翻译模板
    /// </summary>
    [Required, StringLength(4000)] public string Value { get; set; } = "";
    /// <summary>
    /// 是否启用覆盖
    /// </summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// 语言资源列表项 包含回退值与覆盖状态
/// </summary>
/// <param name="Code">配置编码</param>
/// <param name="Module">模块编码</param>
/// <param name="Culture">语言编码</param>
/// <param name="Source">原始文案</param>
/// <param name="Value">当前配置值</param>
/// <param name="DefaultValue">默认配置值</param>
/// <param name="Overridden">是否覆盖默认值</param>
/// <param name="Enabled">启用状态</param>
public sealed record LanguageResourceItem(string Code, string Module, string Culture, string Source,
    string Value, string DefaultValue, bool Overridden, bool Enabled);
