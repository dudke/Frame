// 页面路由 /configuration/mail
using API.Common.Entities;
using SqlSugar;
using System.Text.Json.Serialization;

namespace API.Domains.Configuration.Entities;

/// <summary>
/// 邮件草稿与发送状态 附件只保存本地存储引用
/// </summary>
[SugarTable("sys_mail_message")]
public sealed class MailMessageRecord : BaseEntity
{
    /// <summary>
    /// 发送使用的组织邮件配置编码
    /// </summary>
    [SugarColumn(ColumnDescription = "邮件配置", Length = 40, DefaultValue = "''")] public string AccountCode { get; set; } = "";
    /// <summary>
    /// 附件信息
    /// </summary>
    [SugarColumn(ColumnDescription = "附件信息", ColumnDataType = "text", DefaultValue = "'[]'")] public string AttachmentsJson { get; set; } = "[]";
    /// <summary>
    /// 收件人
    /// </summary>
    [SugarColumn(ColumnDescription = "收件人", Length = 320)] public string To { get; set; } = "";
    /// <summary>
    /// 主题
    /// </summary>
    [SugarColumn(ColumnDescription = "主题", Length = 200)] public string Subject { get; set; } = "";
    /// <summary>
    /// 正文
    /// </summary>
    [SugarColumn(ColumnDescription = "正文", ColumnDataType = "text")] public string Body { get; set; } = "";
    /// <summary>
    /// HTML正文
    /// </summary>
    [SugarColumn(ColumnDescription = "HTML正文")] public bool Html { get; set; }
    /// <summary>
    /// 状态
    /// </summary>
    [SugarColumn(ColumnDescription = "状态", Length = 40)] public string Status { get; set; } = "Draft";
    /// <summary>
    /// 发送时间
    /// </summary>
    [SugarColumn(ColumnDescription = "发送时间", IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? SentAt { get; set; }
    /// <summary>
    /// 错误说明
    /// </summary>
    [SugarColumn(ColumnDescription = "错误说明", Length = 300)] public string Error { get; set; } = "";
}
