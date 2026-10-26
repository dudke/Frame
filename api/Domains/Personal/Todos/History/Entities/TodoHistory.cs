using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Todos.Entities;
[SugarTable("personal_todo_history")]
[SugarIndex("ix_todo_history_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class TodoHistory : AccountFeatureEntity
{
    public long TaskId { get; set; }
    [SugarColumn(Length = 30)] public string Action { get; set; } = "";
    [SugarColumn(Length = 200)] public string Title { get; set; } = "";
    [SugarColumn(ColumnDataType = "text")] public string Notes { get; set; } = "";
    [SugarColumn(Length = 20)] public string Status { get; set; } = "";
    [SugarColumn(Length = 100)] public string ListName { get; set; } = "";
    public int Priority { get; set; }
    public bool Archived { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? DueAt { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? RemindAt { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? CompletedAt { get; set; }
}
[SugarTable("personal_todo_history_child")]
[SugarIndex("ix_todo_history_child", nameof(OwnerUserId), OrderByType.Asc, nameof(HistoryId), OrderByType.Asc)]
public sealed class TodoHistoryChild : AccountFeatureEntity
{
    public long HistoryId { get; set; }
    [SugarColumn(Length = 200)] public string Title { get; set; } = "";
    public bool Completed { get; set; }
    public int Sort { get; set; }
}
