using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 组织内的个人便签 即使管理员也只读取本人内容
/// </summary>
[SugarTable("personal_note", TableDescription = "个人便签")]
[SugarIndex("ix_personal_note_owner", nameof(OrganizationId), OrderByType.Asc, nameof(CreatedByUserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class PersonalNote : BaseEntity
{
    /// <summary>
    /// 便签标题
    /// </summary>
    [SugarColumn(Length = 200, ColumnDescription = "便签标题")]
    public string Title { get; set; } = "";
    /// <summary>
    /// 完整 Markdown 正文
    /// </summary>
    [SugarColumn(ColumnDataType = "text", ColumnDescription = "Markdown 正文 无业务字数上限")]
    public string Content { get; set; } = "";
    /// <summary>
    /// 便签标签
    /// </summary>
    [SugarColumn(Length = 1000, ColumnDescription = "竖线分隔的标签")]
    public string Tags { get; set; } = "";
    /// <summary>
    /// 是否置顶
    /// </summary>
    public bool IsPinned { get; set; }
}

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
