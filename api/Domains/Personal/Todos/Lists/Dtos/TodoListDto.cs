namespace API.Domains.Personal.Todos.Dtos;
public sealed record TodoListInput(string ClientRequestId, int Version, string Name, int Sort);
/// <summary>删除清单时必须明确移到未分类或另一清单。</summary>
public sealed record TodoListDelete(string ClientRequestId, int Version, bool MoveToUnlisted, long? TargetListId);
