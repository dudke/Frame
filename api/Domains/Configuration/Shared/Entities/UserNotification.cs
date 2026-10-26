// 页面路由 /dashboard
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Configuration.Entities;

/// <summary>
/// 持久化站内通知 SignalR 仅负责即时提示
/// </summary>
[SugarTable("sys_notification")]
[SugarIndex("ix_notification_recipient", nameof(UserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class UserNotification : BaseEntity
{
    /// <summary>
    /// 由通知类别业务字典维护，历史消息默认归入系统消息。
    /// </summary>
    [SugarColumn(Length = 100, DefaultValue = "'system'")] public string Category { get; set; } = "system";
    /// <summary>
    /// 发送时的类别名称，字典修改或删除后历史消息仍可读。
    /// </summary>
    [SugarColumn(Length = 100, DefaultValue = "''")] public string CategoryName { get; set; } = "";
    /// <summary>
    /// 接收用户标识
    /// </summary>
    [SugarColumn(ColumnDescription = "接收用户标识")] public long UserId { get; set; }
    /// <summary>
    /// 通知标题
    /// </summary>
    [SugarColumn(ColumnDescription = "通知标题", Length = 200)] public string Title { get; set; } = "";
    /// <summary>
    /// 通知内容
    /// </summary>
    [SugarColumn(ColumnDescription = "通知内容", ColumnDataType = "text")] public string Content { get; set; } = "";
    /// <summary>
    /// 阅读时间
    /// </summary>
    [SugarColumn(ColumnDescription = "阅读时间", IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? ReadAt { get; set; }
}
