using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>便签本即共享空间，邀请与成员关系按便签本隔离。</summary>
[SugarTable("personal_note_book_member")]
[SugarIndex("ux_note_book_member", nameof(NotebookId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, true)]
public sealed class NoteBookMember : BaseEntity
{
    public long NotebookId { get; set; }
    public long UserId { get; set; }
    [SugarColumn(Length = 16)] public string Status { get; set; } = "pending";
}
