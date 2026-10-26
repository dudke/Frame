// 页面路由 /personal/accounting/entries
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 私人收支与转账流水 转账以单行保证两端一致
/// </summary>
[SugarTable("personal_accounting_entry", TableDescription = "个人记账流水")]
[SugarIndex("ix_accounting_owner_time", nameof(CreatedByUserId), OrderByType.Asc, nameof(OccurredAt), OrderByType.Desc)]
[SugarIndex("ux_accounting_actor_request", nameof(CreatedByUserId), OrderByType.Asc, nameof(ClientRequestId), OrderByType.Asc, true)]
public sealed class AccountingEntry : BaseEntity
{
    /// <summary>共享账本空间；一经共享不因退出而恢复为个人数据。</summary>
    [SugarColumn(IsNullable = true)] public long? SharedSpaceId { get; set; }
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
