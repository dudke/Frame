using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Todos.Entities;
[SugarTable("personal_todo_task")]
[SugarIndex("ix_todo_owner_due", nameof(OwnerUserId), OrderByType.Asc, nameof(DueAt), OrderByType.Asc)]
[SugarIndex("ix_todo_owner_list", nameof(OwnerUserId), OrderByType.Asc, nameof(ListId), OrderByType.Asc)]
public sealed class TodoTask : AccountFeatureEntity
{
    [SugarColumn(Length = 200)] public string Title { get; set; } = "";
    [SugarColumn(ColumnDataType = "text")] public string Notes { get; set; } = "";
    [SugarColumn(IsNullable = true)] public long? ListId { get; set; }
    public int Priority { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? DueAt { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? RemindAt { get; set; }
    [SugarColumn(Length = 20)] public string Status { get; set; } = "open";
    public bool Archived { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? CompletedAt { get; set; }
}
[SugarTable("personal_todo_subtask")]
[SugarIndex("ix_todo_subtask", nameof(OwnerUserId), OrderByType.Asc, nameof(TaskId), OrderByType.Asc)]
public sealed class TodoSubtask : AccountFeatureEntity
{
    public long TaskId { get; set; }
    [SugarColumn(Length = 200)] public string Title { get; set; } = "";
    public bool Completed { get; set; }
    public int Sort { get; set; }
}
