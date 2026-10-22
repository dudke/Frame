// 页面路由 /personal/notes/entries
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
