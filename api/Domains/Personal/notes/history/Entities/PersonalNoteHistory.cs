// 页面路由 /personal/notes/history
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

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
