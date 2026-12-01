using API.Authentication.Repositories;
using API.Authentication.Services;
using API.Domains.Personal.Todos.Entities;
using API.Domains.Personal.Todos.Repositories;
using API.Tools.Common;

namespace API.Domains.Personal.Todos.Services;

public sealed class TodoSharingService(TodoSharingRepository members, TodosRepository todos,
    CurrentUser current, IdentityRepository identity)
{
    public Task<List<SharedParticipant>> UsersAsync(string keyword) =>
        identity.SearchSharedParticipantsAsync(current.Id, current.IsAdministrator, keyword);

    private Task<TodoList> OwnerListAsync(long id) => todos.Store.Get<TodoList>(id);

    public Task<bool> InviteAsync(long id, string name) => todos.Store.Transaction(TodosRepository.WriteLock, async () =>
    {
        var list = await OwnerListAsync(id);
        var users = await identity.SearchSharedParticipantsAsync(current.Id, current.IsAdministrator, name.Trim(), true);
        var target = users.SingleOrDefault(x => string.Equals(x.UserName, name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (target == null || !long.TryParse(target.Id, out var user) || user == current.Id)
            throw new BusinessException("受邀账号不存在或不在可邀请范围内");
        var member = await members.MemberAsync(id, user);
        if (member?.Status is "pending" or "active") throw new BusinessException("该用户已加入或正在等待确认");
        if (member == null)
            await members.InsertAsync(new TodoListMember { ListId = id, UserId = user, OwnerUserId = list.OwnerUserId });
        else await SetStatusAsync(member, "pending");
        return true;
    });

    public Task<object> InvitationsAsync() => members.InvitationsAsync(current.Id);

    public Task<bool> ReplyAsync(long id, bool accept) => todos.Store.Transaction(TodosRepository.WriteLock, async () =>
    {
        var member = await members.InvitationAsync(id, current.Id) ?? throw new BusinessException("邀请不存在或已处理");
        if (accept)
        {
            var list = await todos.GetSharedCandidate(member.ListId);
            if (!list.IsShared)
            {
                list.IsShared = true;
                await todos.Store.Save(list);
            }
        }
        await SetStatusAsync(member, accept ? "active" : "rejected");
        return true;
    });

    public async Task<object> MembersAsync(long id)
    {
        await OwnerListAsync(id);
        return await members.ListAsync(id);
    }

    public Task<bool> RemoveAsync(long id, long user) => todos.Store.Transaction(TodosRepository.WriteLock, async () =>
    {
        if (user != current.Id) await OwnerListAsync(id);
        var member = await members.MemberAsync(id, user);
        if (member?.Status is not ("active" or "pending")) throw new BusinessException("成员或邀请不存在");
        await SetStatusAsync(member, "revoked");
        return true;
    });

    private async Task SetStatusAsync(TodoListMember member, string status)
    {
        member.Status = status;
        await members.SaveAsync(member);
    }
}
