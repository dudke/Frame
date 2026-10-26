using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Todos.Entities;
[SugarTable("personal_todo_reminder")]
[SugarIndex("ux_todo_reminder_revision", nameof(TaskId), OrderByType.Asc, nameof(TaskVersion), OrderByType.Asc, true)]
[SugarIndex("ix_todo_reminder_scan", nameof(State), OrderByType.Asc, nameof(NextAttemptAt), OrderByType.Asc)]
[SugarIndex("ix_todo_reminder_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(DeliveredAt), OrderByType.Desc)]
public sealed class TodoReminder : AccountFeatureEntity
{
    public long TaskId { get; set; }
    public int TaskVersion { get; set; }
    [SugarColumn(Length = 200)] public string Title { get; set; } = "";
    [SugarColumn(Length = 20)] public string State { get; set; } = "pending";
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime NextAttemptAt { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime ScheduledAt { get; set; }
    public int Attempts { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? DeliveredAt { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? ReadAt { get; set; }
}
