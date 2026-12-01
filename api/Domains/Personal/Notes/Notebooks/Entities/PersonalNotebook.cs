// 页面路由 /personal/notes/notebooks
using API.Common.Entities;
using SqlSugar;
using System.Text.Json.Serialization;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 组织内本人拥有的一级便签本
/// </summary>
[SugarTable("personal_notebook", TableDescription = "个人便签本")]
[SugarIndex("ix_personal_notebook_owner", nameof(CreatedByUserId), OrderByType.Asc)]
public sealed class PersonalNotebook : BaseEntity
{
    /// <summary>
    /// 便签本名称
    /// </summary>
    [SugarColumn(Length = 80, ColumnDescription = "便签本名称")]
    public string Name { get; set; } = "";
    [SugarColumn(Length = 16, IsNullable = true)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Icon { get; set; }

    [SugarColumn(ColumnDescription = "是否已转为共享便签本", DefaultValue = "false")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsShared { get; set; }
}
