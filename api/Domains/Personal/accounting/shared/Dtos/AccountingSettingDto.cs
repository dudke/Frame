// 页面路由 /personal/accounting/accounts
// 页面路由 /personal/accounting/categories
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Personal.Dtos;

/// <summary>
/// 账户与分类维护共用提交 各操作分别校验字段
/// </summary>
public sealed class AccountingSettingInput
{
    /// <summary>
    /// 分类上级标识
    /// </summary>
    public long? ParentId { get; set; }
    /// <summary>
    /// 录入时同时新建的大类名称
    /// </summary>
    [StringLength(80)] public string? GroupName { get; set; }
    /// <summary>
    /// 账户或分类名称
    /// </summary>
    [Required, StringLength(80)] public string Name { get; set; } = "";
    /// <summary>
    /// 分类类型
    /// </summary>
    public string Kind { get; set; } = "expense";
    /// <summary>
    /// 账户期初余额
    /// </summary>
    public decimal OpeningBalance { get; set; }
    /// <summary>
    /// 分类每月支出预算
    /// </summary>
    public decimal MonthlyBudget { get; set; }
    /// <summary>
    /// 更新版本
    /// </summary>
    public DateTime? Version { get; set; }
}
