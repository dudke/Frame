// 页面路由 /personal/accounting/templates
// 页面路由 /personal/accounting/categories
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Personal.Dtos;

/// <summary>
/// 快捷记账及预算模板配置
/// </summary>
public sealed class AccountingTemplateInput
{
    /// <summary>
    /// 模板名称
    /// </summary>
    [Required, StringLength(80)] public string Name { get; set; } = "";
    /// <summary>
    /// entry 或 budget
    /// </summary>
    [RegularExpression("^(entry|budget)$")] public string Type { get; set; } = "entry";
    /// <summary>
    /// 收入或支出
    /// </summary>
    public string Kind { get; set; } = "expense";
    /// <summary>
    /// 本人分类
    /// </summary>
    public long CategoryId { get; set; }
    /// <summary>
    /// 人民币金额
    /// </summary>
    public decimal Amount { get; set; }
    /// <summary>
    /// 快捷模板的原始币种
    /// </summary>
    [RegularExpression("^(CNY|USD|VND)$")] public string Currency { get; set; } = "CNY";
    /// <summary>
    /// 标签
    /// </summary>
    [StringLength(200)] public string Tags { get; set; } = "";
    /// <summary>
    /// 预算模板完整额度
    /// </summary>
    public List<AccountingBudgetItem> Items { get; set; } = [];
    /// <summary>
    /// 编辑并发版本
    /// </summary>
    public DateTime? Version { get; set; }
}
