// 页面路由 /personal/accounting/accounts
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 个人记账账户 余额由期初金额和有效流水计算
/// </summary>
[SugarTable("personal_account", TableDescription = "个人记账账户")]
public sealed class PersonalAccount : BaseEntity
{
    /// <summary>
    /// 本人账户名称
    /// </summary>
    [SugarColumn(Length = 80)] public string Name { get; set; } = "";
    /// <summary>
    /// 人民币期初余额 负值表示负债
    /// </summary>
    [SugarColumn(Length = 18, DecimalDigits = 2)] public decimal OpeningBalance { get; set; }
}
