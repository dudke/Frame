// 页面路由 /personal/accounting/accounts
// 页面路由 /personal/accounting/categories
// 页面路由 /personal/accounting/currencies
// 页面路由 /personal/accounting/entries
// 页面路由 /personal/accounting/overview
// 页面路由 /personal/accounting/templates
namespace API.Domains.Personal.Dtos;

/// <summary>
/// 记账模块标准查询字段白名单
/// </summary>
public static class AccountingFields
{
    /// <summary>
    /// 汇率维护标准查询字段
    /// </summary>
    public static readonly API.Tools.Common.FieldDefinition[] Currencies = [new("code", "币种编码", "text", true, false), new("name", "币种名称", "text", true, false), new("updatedAt", "修改时间", "date", true, false)];
    /// <summary>
    /// 预算历史标准查询字段
    /// </summary>
    public static readonly API.Tools.Common.FieldDefinition[] BudgetHistory = [new("month", "月份", "text", true, false), new("createdAt", "保存时间", "date", true, false), new("updatedAt", "修改时间", "date", true, false)];
    /// <summary>
    /// 模板配置标准查询字段
    /// </summary>
    public static readonly API.Tools.Common.FieldDefinition[] Templates = [new("name", "模板名称", "text", true, false), new("createdAt", "创建时间", "date", true, false), new("updatedAt", "修改时间", "date", true, false)];
    /// <summary>
    /// 流水公开查询字段
    /// </summary>
    public static readonly API.Tools.Common.FieldDefinition[] Entries = [new("kind", "收支类型", "text", true, false), new("tags", "标签", "text", true, false),
        new("occurredAt", "发生时间", "date", true, false), new("amount", "金额", "number", true, false), new("source", "录入来源", "text", true, false), new("currency", "币种", "text", true, false)];
    /// <summary>
    /// 账户公开查询字段
    /// </summary>
    public static readonly API.Tools.Common.FieldDefinition[] Accounts = [new("name", "账户名称", "text", true, false), new("openingBalance", "期初余额", "number", true, false), new("createdAt", "创建时间", "date", true, false)];

}
