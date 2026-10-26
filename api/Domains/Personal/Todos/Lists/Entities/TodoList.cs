using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Todos.Entities;
[SugarTable("personal_todo_list")]
[SugarIndex("ix_todo_list_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(Sort), OrderByType.Asc)]
public sealed class TodoList : AccountFeatureEntity
{
    [SugarColumn(Length = 100)] public string Name { get; set; } = "";
    public int Sort { get; set; }
}
