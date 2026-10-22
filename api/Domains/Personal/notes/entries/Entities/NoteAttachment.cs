// 页面路由 /personal/notes/entries
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 便签私有附件 文件键不直接向浏览器公开
/// </summary>
[SugarTable("personal_note_attachment", TableDescription = "个人便签附件")]
[SugarIndex("ix_personal_note_attachment_note", nameof(NoteId), OrderByType.Asc)]
public sealed class NoteAttachment : BaseEntity
{
    /// <summary>
    /// 所属便签标识
    /// </summary>
    public long NoteId { get; set; }
    /// <summary>
    /// 原始文件名
    /// </summary>
    [SugarColumn(Length = 260)]
    public string FileName { get; set; } = "";
    /// <summary>
    /// 私有存储键
    /// </summary>
    [SugarColumn(Length = 500)]
    public string StorageKey { get; set; } = "";
    /// <summary>
    /// 实际文件字节数
    /// </summary>
    public long Length { get; set; }
}
