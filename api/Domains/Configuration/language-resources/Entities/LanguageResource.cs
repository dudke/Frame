// 页面路由 /configuration/language-resources
using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Configuration.Entities;
/// <summary>
/// 组织语言资源 覆盖内置文案并供前后端共用
/// </summary>
[SugarTable("sys_language_resource")]
[SugarIndex("ux_sys_language_resource_code_culture", nameof(Code), OrderByType.Asc, nameof(Culture), OrderByType.Asc, true)]
public sealed class LanguageResource : BaseEntity
{
    /// <summary>
    /// 稳定文案键
    /// </summary>
    [SugarColumn(Length = 150)] public string Code { get; set; } = "";
    /// <summary>
    /// 所属功能模块
    /// </summary>
    [SugarColumn(Length = 100)] public string Module { get; set; } = "";
    /// <summary>
    /// 语言编码
    /// </summary>
    [SugarColumn(Length = 10)] public string Culture { get; set; } = "";
    /// <summary>
    /// 前端兼容源文案 仅匹配系统界面文案
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string Source { get; set; } = "";
    /// <summary>
    /// 翻译模板
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string Value { get; set; } = "";
    /// <summary>
    /// 是否覆盖内置文案
    /// </summary>
    public bool Enabled { get; set; } = true;
}
