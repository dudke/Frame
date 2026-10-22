// 页面路由 /personal/accounting/templates
// 页面路由 /personal/accounting/categories
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 本人快捷记账或预算模板 持久保存可重复使用的配置
/// </summary>
[SugarTable("personal_accounting_template", TableDescription = "记账模板")]
public sealed class AccountingTemplate : BaseEntity
{
    /// <summary>
    /// 模板名称
    /// </summary>
    [SugarColumn(Length = 80)] public string Name { get; set; } = "";
    /// <summary>
    /// entry 或 budget
    /// </summary>
    [SugarColumn(Length = 12)] public string Type { get; set; } = "entry";
    /// <summary>
    /// 受业务校验的模板内容
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string Payload { get; set; } = "{}";
}
