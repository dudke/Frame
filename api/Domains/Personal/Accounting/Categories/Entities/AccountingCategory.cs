// 页面路由 /personal/accounting/categories
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 个人收支分类及每月预算 人民币单币种
/// </summary>
[SugarTable("personal_accounting_category", TableDescription = "个人记账分类")]
public sealed class AccountingCategory : BaseEntity
{
    /// <summary>按通用分类目录计算的只读标记。</summary>
    [SugarColumn(IsIgnore = true)] public bool IsDefault { get; set; }
    /// <summary>共享分类随空间授权 私有分类按账号授权</summary>
    [SugarColumn(IsNullable = true)] public long? SharedSpaceId { get; set; }
    /// <summary>来源分类标识。</summary>
    [SugarColumn(IsNullable = true)] public long? SourceCategoryId { get; set; }
    /// <summary>
    /// 上级分类 只允许两级分类
    /// </summary>
    [SugarColumn(IsNullable = true)] public long? ParentId { get; set; }
    /// <summary>
    /// 分类名称
    /// </summary>
    [SugarColumn(Length = 80)] public string Name { get; set; } = "";
    /// <summary>
    /// 分类类型 expense 或 income
    /// </summary>
    [SugarColumn(Length = 12)] public string Kind { get; set; } = "expense";
    /// <summary>
    /// 每月支出限额 零表示不设预算
    /// </summary>
    [SugarColumn(Length = 18, DecimalDigits = 2)] public decimal MonthlyBudget { get; set; }
}
