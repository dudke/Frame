using System.ComponentModel.DataAnnotations;

namespace API.Domains.Personal.Dtos;

/// <summary>
/// Web 与未来 App 共用的人民币流水提交
/// </summary>
public sealed class AccountingInput
{
    /// <summary>
    /// 收支类型
    /// </summary>
    [Required, RegularExpression("^(expense|income|transfer)$")] public string Kind { get; set; } = "expense";
    /// <summary>
    /// 正数金额 最多两位小数
    /// </summary>
    [Range(typeof(decimal), "0.01", "999999999999.99")] public decimal Amount { get; set; }
    /// <summary>
    /// 原始交易币种 缺省使用最近币种
    /// </summary>
    [RegularExpression("^(CNY|USD|VND)$")] public string? Currency { get; set; }
    /// <summary>
    /// 仅由工作簿导入内部赋值的历史汇率
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore] public decimal? ImportExchangeRate { get; set; }

    /// <summary>
    /// 主账户标识
    /// </summary>
    public long AccountId { get; set; }
    /// <summary>
    /// 转入账户标识
    /// </summary>
    public long? ToAccountId { get; set; }
    /// <summary>
    /// 收支分类标识
    /// </summary>
    public long? CategoryId { get; set; }
    /// <summary>
    /// 发生时间 必须传 UTC
    /// </summary>
    public DateTime OccurredAt { get; set; }
    /// <summary>
    /// 备注
    /// </summary>
    [StringLength(500)] public string? Remark { get; set; }
    /// <summary>
    /// Markdown 富文本详细说明
    /// </summary>
    public string? Content { get; set; }
    /// <summary>
    /// 商户或交易对象
    /// </summary>
    [StringLength(120)] public string? Merchant { get; set; }
    /// <summary>
    /// 标签
    /// </summary>
    [Required(AllowEmptyStrings = true), StringLength(200)] public string Tags { get; set; } = "";
    /// <summary>
    /// 请求来源
    /// </summary>
    [Required, RegularExpression("^(web|app|import)$")] public string Source { get; set; } = "web";
    /// <summary>
    /// 新增时生成的 UUID 重试保持相同值
    /// </summary>
    [Required, StringLength(36)] public string ClientRequestId { get; set; } = "";
    /// <summary>
    /// 编辑时携带读取到的版本
    /// </summary>
    public DateTime? Version { get; set; }
}

/// <summary>
/// 列表与导出共用的筛选参数
/// </summary>
public sealed class AccountingQuery
{
    /// <summary>
    /// 页码
    /// </summary>
    [Range(1, 1000000)] public int Page { get; set; } = 1;
    /// <summary>
    /// 每页条数
    /// </summary>
    [Range(1, int.MaxValue)] public int PageSize { get; set; } = 20;
    /// <summary>
    /// 标准字段查询 JSON
    /// </summary>
    public string? Filters { get; set; }
    /// <summary>
    /// 备注关键词
    /// </summary>
    [StringLength(200)] public string? Keyword { get; set; }
    /// <summary>
    /// 仅查询有照片或文件的流水
    /// </summary>
    public bool WithAttachments { get; set; }
    /// <summary>
    /// 收支类型
    /// </summary>
    [RegularExpression("^(expense|income|transfer)$")] public string? Kind { get; set; }
    /// <summary>
    /// 任一端账户
    /// </summary>
    public long? AccountId { get; set; }
    /// <summary>
    /// 分类
    /// </summary>
    public long? CategoryId { get; set; }
    /// <summary>
    /// UTC 起点 包含
    /// </summary>
    public DateTime? From { get; set; }
    /// <summary>
    /// UTC 终点 不包含
    /// </summary>
    public DateTime? Until { get; set; }
    /// <summary>
    /// 金额等于
    /// </summary>
    public decimal? Amount { get; set; }
    /// <summary>
    /// 金额大于等于
    /// </summary>
    public decimal? Minimum { get; set; }
    /// <summary>
    /// 金额小于等于
    /// </summary>
    public decimal? Maximum { get; set; }
}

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

/// <summary>
/// 富文本与附件原子提交 Web 与 App 共用
/// </summary>
public sealed class AccountingCaptureInput
{
    /// <summary>
    /// JSON 编码的 AccountingInput
    /// </summary>
    [Required] public string Payload { get; set; } = "";
    /// <summary>
    /// 需要保留的本人当前流水附件
    /// </summary>
    public List<long> RetainedAttachmentIds { get; set; } = [];
    /// <summary>
    /// 本次新增文件
    /// </summary>
    public List<IFormFile> Files { get; set; } = [];
}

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
/// <summary>
/// 一键记账以服务端当前时间记录并支持安全重试
/// </summary>
public sealed class AccountingQuickInput
{
    /// <summary>
    /// 最近选中的账户 零时使用首个可用账户
    /// </summary>
    public long AccountId { get; set; }
    /// <summary>
    /// 一次确认生成一个 UUID 重试不变
    /// </summary>
    public string ClientRequestId { get; set; } = "";
}

/// <summary>
/// 2026 年十月十九日参考汇率 每单位币种折合人民币
/// </summary>
public static class AccountingCurrencies
{
    /// <summary>
    /// 仅用于初始化数据库 不覆盖用户编辑
    /// </summary>
    public static readonly AccountingCurrencyOption[] Options = [new("CNY", "人民币", 2, 1m), new("USD", "美元", 2, 6.6808m), new("VND", "越南盾", 0, 0.000258000246m)];

}
/// <summary>
/// 录入与汇总共用币种定义
/// </summary>
/// <param name="Code">ISO 币种编码</param>
/// <param name="Name">显示名称</param>
/// <param name="Decimals">小数位数</param>
/// <param name="ExchangeRate">折合人民币参考汇率</param>
public sealed record AccountingCurrencyOption(string Code, string Name, int Decimals, decimal ExchangeRate);

/// <summary>
/// 新增币种配置 编码与金额精度创建后固定
/// </summary>
public sealed class AccountingCurrencyCreateInput
{
    /// <summary>
    /// 三位字母币种编码
    /// </summary>
    [Required, RegularExpression("^[A-Za-z]{3}$")] public string Code { get; set; } = "";
    /// <summary>
    /// 币种名称
    /// </summary>
    [Required, StringLength(80)] public string Name { get; set; } = "";
    /// <summary>
    /// 金额小数位 与现有金额存储精度一致
    /// </summary>
    [Range(0, 2)] public int Decimals { get; set; } = 2;
    /// <summary>
    /// 币种折合人民币报价 越南盾沿用反向报价
    /// </summary>
    public decimal QuotedRate { get; set; }
    /// <summary>
    /// 人民币折外币或外币折人民币 空值保留已有方向
    /// </summary>
    [RegularExpression("^(cny-to-foreign|foreign-to-cny)$")] public string? QuoteDirection { get; set; }
}

/// <summary>
/// 汇率维护输入 编码及精度不允许更改
/// </summary>
public sealed class AccountingCurrencyInput
{
    /// <summary>
    /// 显示名称
    /// </summary>
    [Required, StringLength(80)] public string Name { get; set; } = "";
    /// <summary>
    /// 美元报价为美元折人民币 越南盾报价为人民币折越南盾
    /// </summary>
    public decimal QuotedRate { get; set; }
    /// <summary>
    /// 人民币折外币或外币折人民币 空值保留已有方向
    /// </summary>
    [RegularExpression("^(cny-to-foreign|foreign-to-cny)$")] public string? QuoteDirection { get; set; }
    /// <summary>
    /// 当前并发版本
    /// </summary>
    public DateTime? Version { get; set; }
}

/// <summary>
/// 工作簿字段白名单 实体字段优先读取实体说明 附表字段使用显示元数据
/// </summary>
public sealed class AccountingWorkbookRow
{
    /// <summary>
    /// 请求标识
    /// </summary>
    [System.ComponentModel.DisplayName("请求标识")] public string ClientRequestId { get; set; } = "";
    /// <summary>
    /// 类型
    /// </summary>
    [System.ComponentModel.DisplayName("类型")] public string Kind { get; set; } = "";
    /// <summary>
    /// 金额
    /// </summary>
    [System.ComponentModel.DisplayName("金额")] public string Amount { get; set; } = "";
    /// <summary>
    /// 账户
    /// </summary>
    [System.ComponentModel.DisplayName("账户")] public string AccountName { get; set; } = "";
    /// <summary>
    /// 转入账户
    /// </summary>
    [System.ComponentModel.DisplayName("转入账户")] public string ToAccountName { get; set; } = "";
    /// <summary>
    /// 分类
    /// </summary>
    [System.ComponentModel.DisplayName("分类")] public string CategoryPath { get; set; } = "";
    /// <summary>
    /// 发生时间UTC
    /// </summary>
    [System.ComponentModel.DisplayName("发生时间UTC")] public string OccurredAt { get; set; } = "";
    /// <summary>
    /// 备注
    /// </summary>
    [System.ComponentModel.DisplayName("备注")] public string Remark { get; set; } = "";
    /// <summary>
    /// 商户或交易对象
    /// </summary>
    [System.ComponentModel.DisplayName("商户或交易对象")] public string Merchant { get; set; } = "";
    /// <summary>
    /// 标签
    /// </summary>
    [System.ComponentModel.DisplayName("标签")] public string Tags { get; set; } = "";
    /// <summary>
    /// 图片1
    /// </summary>
    [System.ComponentModel.DisplayName("图片1")] public string Image1 { get; set; } = "";
    /// <summary>
    /// 图片2
    /// </summary>
    [System.ComponentModel.DisplayName("图片2")] public string Image2 { get; set; } = "";
    /// <summary>
    /// 图片3
    /// </summary>
    [System.ComponentModel.DisplayName("图片3")] public string Image3 { get; set; } = "";
    /// <summary>
    /// 图片4
    /// </summary>
    [System.ComponentModel.DisplayName("图片4")] public string Image4 { get; set; } = "";
    /// <summary>
    /// 图片5
    /// </summary>
    [System.ComponentModel.DisplayName("图片5")] public string Image5 { get; set; } = "";
    /// <summary>
    /// 币种
    /// </summary>
    [System.ComponentModel.DisplayName("币种")] public string Currency { get; set; } = "";
    /// <summary>
    /// 汇率
    /// </summary>
    [System.ComponentModel.DisplayName("汇率")] public string ExchangeRate { get; set; } = "";
    /// <summary>
    /// 折合人民币
    /// </summary>
    [System.ComponentModel.DisplayName("折合人民币")] public string BaseAmount { get; set; } = "";
    /// <summary>
    /// 分段序号
    /// </summary>
    [System.ComponentModel.DisplayName("分段序号")] public string Part { get; set; } = "";
    /// <summary>
    /// 详细说明
    /// </summary>
    [System.ComponentModel.DisplayName("详细说明")] public string Content { get; set; } = "";
}
