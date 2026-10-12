using SqlSugar;

namespace API.Entities;

/// <summary>
/// 持久化站内通知 SignalR 仅负责即时提示
/// </summary>
[SugarTable("sys_notification")]
[SugarIndex("ix_notification_recipient", nameof(UserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class UserNotification : BaseEntity
{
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
