namespace API.Domains.Personal.Todos.Dtos;
/// <summary>列表只公开业务字段 完整备注与子任务从详情读取</summary>
public sealed record TodoTaskView(long Id, string Title, string Notes, long? ListId, int Priority, DateTime? DueAt,
    DateTime? RemindAt, string Status, bool Archived, bool IsPinned, int Version, DateTime? CompletedAt, DateTime CreatedAt, DateTime? StartAt)
{
    /// <summary>待办任务：将实体转换为展示数据。</summary>
    /// <param name="row">数据记录。</param>
    /// <returns>操作结果。</returns>
    public static TodoTaskView From(API.Domains.Personal.Todos.Entities.TodoTask row) => new(row.Id, row.Title, row.Notes,
        row.ListId, row.Priority, row.DueAt, row.RemindAt, row.Status, row.Archived, row.IsPinned, row.Version, row.CompletedAt, row.CreatedAt, row.StartAt);
}
/// <summary>待办子任务的输入数据</summary>
/// <param name="Id">标识。</param>
/// <param name="Title">标题。</param>
/// <param name="Completed">是否已完成。</param>
public sealed record TodoChildInput(long Id, string Title, bool Completed);
/// <summary>保存待办任务的请求</summary>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
/// <param name="Version">并发版本号。</param>
/// <param name="Title">标题。</param>
/// <param name="Notes">备注正文。</param>
/// <param name="ListId">待办清单标识。</param>
/// <param name="Priority">优先级。</param>
/// <param name="DueAt">截止时间。</param>
/// <param name="RemindAt">提醒时间。</param>
/// <param name="Children">子任务列表。</param>
/// <param name="StartAt">开始时间。</param>
/// <param name="RemovedAttachmentIds">要移除的附件标识。</param>
public sealed record TodoTaskInput(string ClientRequestId, int Version, string Title, string? Notes, long? ListId, int Priority, DateTime? DueAt, DateTime? RemindAt, TodoChildInput[] Children, DateTime? StartAt = null, long[]? RemovedAttachmentIds = null);

public sealed class TodoAttachmentInput
{
    public string Payload { get; set; } = "";
    public List<IFormFile> Files { get; set; } = [];
}
/// <summary>待办状态操作请求</summary>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
/// <param name="Version">并发版本号。</param>
/// <param name="Action">操作类型。</param>
public sealed record TodoActionInput(string ClientRequestId, int Version, string Action);
/// <summary>待办任务查询条件</summary>
public sealed class TodoQuery
{
    /// <summary>页码。</summary>
    public int Page { get; set; } = 1;
    /// <summary>每页条数。</summary>
    public int PageSize { get; set; } = 20;
    /// <summary>筛选条件。</summary>
    public string? Filters { get; set; }
    /// <summary>快捷筛选模式。</summary>
    public string Quick { get; set; } = "all";
    /// <summary>用户时区。</summary>
    public string TimeZone { get; set; } = "Asia/Shanghai";
    /// <summary>搜索关键字。</summary>
    public string? Keyword { get; set; }
    /// <summary>待办清单标识。</summary>
    public long? ListId { get; set; }
    /// <summary>优先级。</summary>
    public int? Priority { get; set; }
    /// <summary>业务状态。</summary>
    public string? Status { get; set; }
    /// <summary>是否已归档。</summary>
    public bool Archived { get; set; }
    /// <summary>同时返回归档与未归档的任务。</summary>
    public bool IncludeArchived { get; set; }
    /// <summary>只查看置顶任务。</summary>
    public bool PinnedOnly { get; set; }
}
