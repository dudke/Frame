namespace API.Domains.Personal.Todos.Dtos;

/// <summary>历史列表只传输快照摘要 完整快照和子任务保留在详情接口</summary>
public sealed record TodoHistoryView(long Id, long TaskId, string Action, string Title, string Notes, string Status,
    DateTime CreatedAt, DateTime? CompletedAt, string ListName, int Priority, DateTime? DueAt, DateTime? RemindAt, bool Archived)
{
    /// <summary>待办历史：将实体转换为展示数据。</summary>
    /// <param name="row">数据记录。</param>
    /// <returns>操作结果。</returns>
    public static TodoHistoryView From(API.Domains.Personal.Todos.Entities.TodoHistory row) => new(row.Id, row.TaskId,
        row.Action, row.Title, row.Notes, row.Status, row.CreatedAt, row.CompletedAt, row.ListName, row.Priority,
        row.DueAt, row.RemindAt, row.Archived);
}
