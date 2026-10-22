// 页面路由 /personal/accounting/currencies
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 本人可维护的币种汇率 流水保留独立历史快照
/// </summary>
[SugarTable("personal_accounting_currency", TableDescription = "个人记账汇率")]
[SugarIndex("ux_accounting_currency_owner", nameof(OrganizationId), OrderByType.Asc, nameof(CreatedByUserId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class AccountingCurrency : BaseEntity
{
    /// <summary>
    /// 稳定币种编码
    /// </summary>
    [SugarColumn(Length = 3)] public string Code { get; set; } = "CNY";
    /// <summary>
    /// 币种名称
    /// </summary>
    [SugarColumn(Length = 80)] public string Name { get; set; } = "";
    /// <summary>
    /// 金额小数位
    /// </summary>
    public int Decimals { get; set; }
    /// <summary>
    /// 每单位币种折合人民币
    /// </summary>
    [SugarColumn(Length = 24, DecimalDigits = 12)] public decimal ExchangeRate { get; set; } = 1;
    /// <summary>
    /// 报价方向 空值沿用旧版币种方向以兼容已有配置
    /// </summary>
    [SugarColumn(Length = 20, IsNullable = true)] public string? QuoteDirection { get; set; }
}
