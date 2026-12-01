namespace API.Domains.Personal.Todos.Dtos;
/// <summary>清单选项与列表共用的公开字段</summary>
public sealed record TodoListView(long Id, string Name, int Sort, int Version, DateTime CreatedAt, bool IsShared = false, bool IsOwner = true);
/// <summary>保存待办清单的请求</summary>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
/// <param name="Version">并发版本号。</param>
/// <param name="Name">名称。</param>
/// <param name="Sort">排序值。</param>
public sealed record TodoListInput(string ClientRequestId, int Version, string Name, int Sort);
/// <summary>删除清单时必须明确移到未分类或另一清单</summary>
public sealed record TodoListDelete(string ClientRequestId, int Version, bool MoveToUnlisted, long? TargetListId);

public sealed record TodoInviteInput([property: System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(100)] string UserName);
public sealed record TodoReplyInput([property: System.ComponentModel.DataAnnotations.Required] bool? Accept);
