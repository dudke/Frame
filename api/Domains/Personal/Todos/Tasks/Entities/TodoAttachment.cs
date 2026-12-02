using API.Domains.Personal.Entities;
using SqlSugar;

namespace API.Domains.Personal.Todos.Entities;

[SugarTable("personal_todo_attachment")]
[SugarIndex("ix_todo_attachment_task", nameof(TaskId), OrderByType.Asc)]
public sealed class TodoAttachment : AccountFeatureEntity
{
    public long TaskId { get; set; }
    [SugarColumn(Length = 260)] public string FileName { get; set; } = "";
    [SugarColumn(Length = 500)] public string StorageKey { get; set; } = "";
    public long Length { get; set; }
}
