using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Todos.Entities;
/// <summary>待办任务历史快照</summary>
[SugarTable("personal_todo_history")]
[SugarIndex("ix_todo_history_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class TodoHistory : AccountFeatureEntity
{
    /// <summary>待办任务标识。</summary>
    public long TaskId { get; set; }
    [SugarColumn(IsNullable = true)] public long? SharedListId { get; set; }
    /// <summary>操作类型。</summary>
    [SugarColumn(Length = 30)] public string Action { get; set; } = "";
    /// <summary>标题。</summary>
    [SugarColumn(Length = 200)] public string Title { get; set; } = "";
    /// <summary>备注正文。</summary>
    [SugarColumn(ColumnDataType = "text")] public string Notes { get; set; } = "";
    /// <summary>业务状态。</summary>
    [SugarColumn(Length = 20)] public string Status { get; set; } = "";
    /// <summary>清单名称快照。</summary>
    [SugarColumn(Length = 100)] public string ListName { get; set; } = "";
    /// <summary>优先级。</summary>
    public int Priority { get; set; }
    /// <summary>是否已归档。</summary>
    public bool Archived { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? StartAt { get; set; }
    /// <summary>截止时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? DueAt { get; set; }
    /// <summary>提醒时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? RemindAt { get; set; }
    /// <summary>完成时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? CompletedAt { get; set; }
}
/// <summary>待办历史子任务快照</summary>
[SugarTable("personal_todo_history_child")]
[SugarIndex("ix_todo_history_child", nameof(OwnerUserId), OrderByType.Asc, nameof(HistoryId), OrderByType.Asc)]
public sealed class TodoHistoryChild : AccountFeatureEntity
{
    /// <summary>历史快照标识。</summary>
    public long HistoryId { get; set; }
    /// <summary>标题。</summary>
    [SugarColumn(Length = 200)] public string Title { get; set; } = "";
    /// <summary>是否已完成。</summary>
    public bool Completed { get; set; }
    /// <summary>排序值。</summary>
    public int Sort { get; set; }
}
