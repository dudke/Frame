// 页面路由 /configuration/mail
using API.Common.Entities;
using SqlSugar;
using System.Text.Json.Serialization;

namespace API.Domains.Logs.Entities;

/// <summary>
/// 每次邮件发送的结果及耗时 失败同样保留记录
/// </summary>
[SugarTable("log_mail_delivery")]
public sealed class MailDeliveryLog : BaseEntity
{
    /// <summary>
    /// 本次实际使用的邮件配置编码
    /// </summary>
    [SugarColumn(ColumnDescription = "邮件配置", Length = 40, DefaultValue = "''")] public string AccountCode { get; set; } = "";
    /// <summary>
    /// 邮件标识
    /// </summary>
    [SugarColumn(ColumnDescription = "邮件标识")] public long MessageId { get; set; }
    /// <summary>
    /// 收件人
    /// </summary>
    [SugarColumn(ColumnDescription = "收件人", Length = 320)] public string To { get; set; } = "";
    /// <summary>
    /// 主题
    /// </summary>
    [SugarColumn(ColumnDescription = "主题", Length = 200)] public string Subject { get; set; } = "";
    /// <summary>
    /// 发送结果
    /// </summary>
    [SugarColumn(ColumnDescription = "发送结果")] public bool IsSuccess { get; set; }
    /// <summary>
    /// 结果说明
    /// </summary>
    [SugarColumn(ColumnDescription = "结果说明", Length = 300)] public string Result { get; set; } = "";
    /// <summary>
    /// 耗时毫秒
    /// </summary>
    [SugarColumn(ColumnDescription = "耗时毫秒")] public long ElapsedMilliseconds { get; set; }
}
