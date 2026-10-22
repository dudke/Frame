// 页面路由 /personal/notes/notebooks
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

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
