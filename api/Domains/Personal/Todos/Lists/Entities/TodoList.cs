using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Todos.Entities;
/// <summary>待办清单</summary>
[SugarTable("personal_todo_list")]
[SugarIndex("ix_todo_list_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(Sort), OrderByType.Asc)]
public sealed class TodoList : AccountFeatureEntity
{
    /// <summary>名称。</summary>
    [SugarColumn(Length = 100)] public string Name { get; set; } = "";
    /// <summary>排序值。</summary>
    public int Sort { get; set; }
}
