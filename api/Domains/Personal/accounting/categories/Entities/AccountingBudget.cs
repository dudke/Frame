// 页面路由 /personal/accounting/categories
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 每次保存的月度预算快照 历史不会被后续月份覆盖
/// </summary>
[SugarTable("personal_accounting_budget", TableDescription = "月度预算历史")]
[SugarIndex("ix_accounting_budget_month", nameof(OrganizationId), OrderByType.Asc, nameof(CreatedByUserId), OrderByType.Asc, nameof(Month), OrderByType.Desc)]
public sealed class AccountingBudget : BaseEntity
{
    /// <summary>
    /// 本地业务月份 yyyy-MM
    /// </summary>
    [SugarColumn(Length = 7)] public string Month { get; set; } = "";
    /// <summary>
    /// 含分类名称的一级预算快照
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string Payload { get; set; } = "[]";
}
