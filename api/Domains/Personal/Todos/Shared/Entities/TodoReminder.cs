using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Todos.Entities;
/// <summary>待办提醒投递记录</summary>
[SugarTable("personal_todo_reminder")]
[SugarIndex("ux_todo_reminder_revision", nameof(TaskId), OrderByType.Asc, nameof(TaskVersion), OrderByType.Asc, true)]
[SugarIndex("ix_todo_reminder_scan", nameof(State), OrderByType.Asc, nameof(NextAttemptAt), OrderByType.Asc)]
[SugarIndex("ix_todo_reminder_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(DeliveredAt), OrderByType.Desc)]
public sealed class TodoReminder : AccountFeatureEntity
{
    /// <summary>待办任务标识。</summary>
    public long TaskId { get; set; }
    /// <summary>任务版本号。</summary>
    public int TaskVersion { get; set; }
    /// <summary>标题。</summary>
    [SugarColumn(Length = 200)] public string Title { get; set; } = "";
    /// <summary>处理状态。</summary>
    [SugarColumn(Length = 20)] public string State { get; set; } = "pending";
    /// <summary>下次投递时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime NextAttemptAt { get; set; }
    /// <summary>计划提醒时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime ScheduledAt { get; set; }
    /// <summary>已尝试投递次数。</summary>
    public int Attempts { get; set; }
    /// <summary>投递时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? DeliveredAt { get; set; }
    /// <summary>已读时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? ReadAt { get; set; }
}
