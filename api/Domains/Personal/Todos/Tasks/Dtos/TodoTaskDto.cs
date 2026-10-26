namespace API.Domains.Personal.Todos.Dtos;
public sealed record TodoChildInput(long Id, string Title, bool Completed);
public sealed record TodoTaskInput(string ClientRequestId, int Version, string Title, string? Notes, long? ListId, int Priority, DateTime? DueAt, DateTime? RemindAt, TodoChildInput[] Children);
public sealed record TodoActionInput(string ClientRequestId, int Version, string Action);
public sealed class TodoQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Filters { get; set; }
    public string Quick { get; set; } = "all";
    public string TimeZone { get; set; } = "Asia/Shanghai";
    public string? Keyword { get; set; }
    public long? ListId { get; set; }
    public int? Priority { get; set; }
    public string? Status { get; set; }
    public bool Archived { get; set; }
}
