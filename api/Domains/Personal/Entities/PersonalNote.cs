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
    /// 所属便签本 空值表示默认便签本并承接历史记录
    /// </summary>
    [SugarColumn(IsNullable = true, ColumnDescription = "便签本")]
    public long? NotebookId { get; set; }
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
/// 组织内本人拥有的一级便签本
/// </summary>
[SugarTable("personal_notebook", TableDescription = "个人便签本")]
[SugarIndex("ix_personal_notebook_owner", nameof(OrganizationId), OrderByType.Asc, nameof(CreatedByUserId), OrderByType.Asc)]
public sealed class PersonalNotebook : BaseEntity
{
    /// <summary>
    /// 便签本名称
    /// </summary>
    [SugarColumn(Length = 80, ColumnDescription = "便签本名称")]
    public string Name { get; set; } = "";
}

/// <summary>
/// 便签业务操作的只读版本快照 与正文写入处于同一事务
/// </summary>
[SugarTable("personal_note_history", TableDescription = "个人便签历史")]
[SugarIndex("ix_personal_note_history_owner", nameof(OrganizationId), OrderByType.Asc, nameof(CreatedByUserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
[SugarIndex("ix_personal_note_history_note", nameof(NoteId), OrderByType.Asc)]
public sealed class PersonalNoteHistory : BaseEntity
{
    /// <summary>
    /// 原便签标识 删除原便签后仍保留
    /// </summary>
    public long NoteId { get; set; }
    /// <summary>
    /// 操作类型 create update move delete import baseline
    /// </summary>
    [SugarColumn(Length = 20)] public string Operation { get; set; } = "";
    /// <summary>
    /// 当时的便签本标识 空值表示默认本
    /// </summary>
    [SugarColumn(IsNullable = true)] public long? NotebookId { get; set; }
    /// <summary>
    /// 当时的便签本名称 空字符串表示默认本
    /// </summary>
    [SugarColumn(Length = 80)] public string NotebookName { get; set; } = "";
    /// <summary>
    /// 移动前的便签本名称 空字符串表示默认本
    /// </summary>
    [SugarColumn(Length = 80)] public string PreviousNotebookName { get; set; } = "";
    /// <summary>
    /// 当时的标题
    /// </summary>
    [SugarColumn(Length = 200)] public string Title { get; set; } = "";
    /// <summary>
    /// 当时的完整 Markdown 正文
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string Content { get; set; } = "";
    /// <summary>
    /// 当时的标签编码
    /// </summary>
    [SugarColumn(Length = 1000)] public string Tags { get; set; } = "";
    /// <summary>
    /// 当时是否置顶
    /// </summary>
    public bool IsPinned { get; set; }
    /// <summary>
    /// 当时的附件名称与大小 不含存储路径
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string AttachmentsJson { get; set; } = "[]";
    /// <summary>
    /// 对应正文版本的数据库精度 UTC 时间
    /// </summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime VersionAt { get; set; }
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
