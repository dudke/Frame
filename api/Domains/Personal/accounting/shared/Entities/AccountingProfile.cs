// 页面路由 /personal/accounting/accounts
// 页面路由 /personal/accounting/categories
// 页面路由 /personal/accounting/currencies
// 页面路由 /personal/accounting/entries
// 页面路由 /personal/accounting/overview
// 页面路由 /personal/accounting/templates
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 个人记账初始化标记 删除默认分类后不重复恢复
/// </summary>
[SugarTable("personal_accounting_profile", TableDescription = "个人记账初始化")]
[SugarIndex("ux_accounting_profile_owner", nameof(OrganizationId), OrderByType.Asc, nameof(CreatedByUserId), OrderByType.Asc, true)]
public sealed class AccountingProfile : BaseEntity
{
    /// <summary>
    /// 最近一次成功记账选择的账户
    /// </summary>
    public long DefaultAccountId { get; set; }
    /// <summary>
    /// 最近使用的录入币种
    /// </summary>
    [SugarColumn(Length = 3, DefaultValue = "'CNY'")] public string DefaultCurrency { get; set; } = "CNY";
    /// <summary>
    /// 已初始化的默认分类版本
    /// </summary>
    [SugarColumn(DefaultValue = "0")] public int DefaultsVersion { get; set; }
}
