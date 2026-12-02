using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Todos.Entities;
/// <summary>待办任务</summary>
[SugarTable("personal_todo_task")]
[SugarIndex("ix_todo_owner_due", nameof(OwnerUserId), OrderByType.Asc, nameof(DueAt), OrderByType.Asc)]
[SugarIndex("ix_todo_owner_list", nameof(OwnerUserId), OrderByType.Asc, nameof(ListId), OrderByType.Asc)]
public sealed class TodoTask : AccountFeatureEntity
{
    /// <summary>标题。</summary>
    [SugarColumn(Length = 200)] public string Title { get; set; } = "";
    /// <summary>备注正文。</summary>
    [SugarColumn(ColumnDataType = "text")] public string Notes { get; set; } = "";
    /// <summary>待办清单标识。</summary>
    [SugarColumn(IsNullable = true)] public long? ListId { get; set; }
    /// <summary>优先级。</summary>
    public int Priority { get; set; }
    /// <summary>开始时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? StartAt { get; set; }
    /// <summary>截止时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? DueAt { get; set; }
    /// <summary>提醒时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? RemindAt { get; set; }
    /// <summary>业务状态。</summary>
    [SugarColumn(Length = 20)] public string Status { get; set; } = "open";
    /// <summary>是否置顶。</summary>
    [SugarColumn(DefaultValue = "false")] public bool IsPinned { get; set; }
    /// <summary>是否已归档。</summary>
    public bool Archived { get; set; }
    /// <summary>完成时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? CompletedAt { get; set; }
}
/// <summary>待办子任务</summary>
[SugarTable("personal_todo_subtask")]
[SugarIndex("ix_todo_subtask", nameof(OwnerUserId), OrderByType.Asc, nameof(TaskId), OrderByType.Asc)]
public sealed class TodoSubtask : AccountFeatureEntity
{
    /// <summary>待办任务标识。</summary>
    public long TaskId { get; set; }
    /// <summary>标题。</summary>
    [SugarColumn(Length = 200)] public string Title { get; set; } = "";
    /// <summary>是否已完成。</summary>
    public bool Completed { get; set; }
    /// <summary>排序值。</summary>
    public int Sort { get; set; }
}
