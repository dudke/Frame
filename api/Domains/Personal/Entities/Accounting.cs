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

/// <summary>
/// 个人收支分类及每月预算 人民币单币种
/// </summary>
[SugarTable("personal_accounting_category", TableDescription = "个人记账分类")]
public sealed class AccountingCategory : BaseEntity
{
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

/// <summary>
/// 私人收支与转账流水 转账以单行保证两端一致
/// </summary>
[SugarTable("personal_accounting_entry", TableDescription = "个人记账流水")]
[SugarIndex("ix_accounting_owner_time", nameof(OrganizationId), OrderByType.Asc, nameof(CreatedByUserId), OrderByType.Asc, nameof(OccurredAt), OrderByType.Desc)]
[SugarIndex("ux_accounting_request", nameof(OrganizationId), OrderByType.Asc, nameof(CreatedByUserId), OrderByType.Asc, nameof(ClientRequestId), OrderByType.Asc, true)]
public sealed class AccountingEntry : BaseEntity
{
    /// <summary>
    /// 收支类型 expense income transfer
    /// </summary>
    [SugarColumn(Length = 12, ColumnDescription = "收支类型")] public string Kind { get; set; } = "expense";
    /// <summary>
    /// 正数人民币金额
    /// </summary>
    [SugarColumn(Length = 18, DecimalDigits = 2, ColumnDescription = "金额")] public decimal Amount { get; set; }
    /// <summary>
    /// 原始交易币种
    /// </summary>
    [SugarColumn(Length = 3, DefaultValue = "'CNY'", ColumnDescription = "币种")] public string Currency { get; set; } = "CNY";
    /// <summary>
    /// 入账时每单位外币对应人民币的汇率快照
    /// </summary>
    [SugarColumn(Length = 24, DecimalDigits = 12, DefaultValue = "1", ColumnDescription = "汇率")] public decimal ExchangeRate { get; set; } = 1;
    /// <summary>
    /// 折合人民币金额 汇总及余额使用此列
    /// </summary>
    [SugarColumn(Length = 26, DecimalDigits = 8, DefaultValue = "0", ColumnDescription = "折合人民币")] public decimal BaseAmount { get; set; }

    /// <summary>
    /// 收入账户或支出及转出账户
    /// </summary>
    public long AccountId { get; set; }
    /// <summary>
    /// 转入账户 非转账为空
    /// </summary>
    [SugarColumn(IsNullable = true)] public long? ToAccountId { get; set; }
    /// <summary>
    /// 收支分类 转账为空
    /// </summary>
    [SugarColumn(IsNullable = true)] public long? CategoryId { get; set; }
    /// <summary>
    /// 实际发生时间 UTC
    /// </summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", ColumnDescription = "发生时间UTC")] public DateTime OccurredAt { get; set; }
    /// <summary>
    /// 备注
    /// </summary>
    [SugarColumn(Length = 500, ColumnDescription = "备注")] public string Remark { get; set; } = "";
    /// <summary>
    /// Markdown 富文本说明
    /// </summary>
    [SugarColumn(ColumnDataType = "text", DefaultValue = "''", ColumnDescription = "详细说明")] public string Content { get; set; } = "";
    /// <summary>
    /// 商户或交易对象
    /// </summary>
    [SugarColumn(Length = 120, DefaultValue = "''", ColumnDescription = "商户或交易对象")] public string Merchant { get; set; } = "";
    /// <summary>
    /// 标签文本
    /// </summary>
    [SugarColumn(Length = 200, DefaultValue = "''", ColumnDescription = "标签")] public string Tags { get; set; } = "";
    /// <summary>
    /// 多文件录入请求指纹 由服务器计算
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(Length = 64, DefaultValue = "''")] public string CaptureFingerprint { get; set; } = "";
    /// <summary>
    /// 录入来源 web app import
    /// </summary>
    [SugarColumn(Length = 12)] public string Source { get; set; } = "web";
    /// <summary>
    /// 客户端生成的请求标识 重试及删除后仍保留唯一性
    /// </summary>
    [SugarColumn(Length = 36, ColumnDescription = "请求标识")] public string ClientRequestId { get; set; } = "";
}

/// <summary>
/// 流水私有照片及文件 不向客户端暴露存储键
/// </summary>
[SugarTable("personal_accounting_attachment", TableDescription = "记账私有附件")]
[SugarIndex("ix_accounting_attachment_entry", nameof(EntryId), OrderByType.Asc)]
public sealed class AccountingAttachment : BaseEntity
{
    /// <summary>
    /// 所属流水
    /// </summary>
    public long EntryId { get; set; }
    /// <summary>
    /// 原始文件名
    /// </summary>
    [SugarColumn(Length = 260)] public string FileName { get; set; } = "";
    /// <summary>
    /// 服务端私有存储键
    /// </summary>
    [SugarColumn(Length = 500)] public string StorageKey { get; set; } = "";
    /// <summary>
    /// 实际字节数
    /// </summary>
    public long Length { get; set; }
}

/// <summary>
/// 本人快捷记账或预算模板 持久保存可重复使用的配置
/// </summary>
[SugarTable("personal_accounting_template", TableDescription = "记账模板")]
public sealed class AccountingTemplate : BaseEntity
{
    /// <summary>
    /// 模板名称
    /// </summary>
    [SugarColumn(Length = 80)] public string Name { get; set; } = "";
    /// <summary>
    /// entry 或 budget
    /// </summary>
    [SugarColumn(Length = 12)] public string Type { get; set; } = "entry";
    /// <summary>
    /// 受业务校验的模板内容
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string Payload { get; set; } = "{}";
}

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
