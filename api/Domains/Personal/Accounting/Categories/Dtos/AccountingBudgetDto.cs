// 页面路由 /personal/accounting/categories
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Personal.Dtos;

/// <summary>
/// 一级分类预算额度及历史名称
/// </summary>
public sealed class AccountingBudgetItem
{
    /// <summary>
    /// 本人一级支出分类
    /// </summary>
    public long CategoryId { get; set; }
    /// <summary>
    /// 保存时由服务器赋值的分类名称
    /// </summary>
    public string Name { get; set; } = "";
    /// <summary>
    /// 人民币预算额度
    /// </summary>
    public decimal Amount { get; set; }
}

/// <summary>
/// 当前月份预算完整快照及并发版本
/// </summary>
public sealed class AccountingBudgetInput
{
    /// <summary>小程序持续生效的月度预算。</summary>
    public bool Recurring { get; set; }
    /// <summary>月度总额度，不能小于分类分配之和。</summary>
    public decimal? Total { get; set; }
    /// <summary>
    /// yyyy-MM 月份
    /// </summary>
    public string Month { get; set; } = "";
    /// <summary>
    /// 完整一级分类额度
    /// </summary>
    public List<AccountingBudgetItem> Items { get; set; } = [];
    /// <summary>
    /// 读取时最近预算快照版本
    /// </summary>
    public DateTime? Version { get; set; }
}
