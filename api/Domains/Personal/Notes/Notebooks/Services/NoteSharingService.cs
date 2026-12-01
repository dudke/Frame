using API.Authentication.Repositories;
using API.Authentication.Services;
using API.Common.Repositories;
using API.Domains.Personal.Entities;
using API.Domains.Personal.Repositories;
using API.Tools.Common;

namespace API.Domains.Personal.Services;

public sealed class NoteSharingService(NoteSharingRepository members, NotesRepository notes, DatabaseUnitOfWork unit,
    CurrentUser current, IdentityRepository identity)
{
    public Task<List<SharedParticipant>> UsersAsync(string keyword) =>
        identity.SearchSharedParticipantsAsync(current.Id, current.IsAdministrator, keyword);

    private async Task<PersonalNotebook> OwnerBookAsync(long id)
    {
        var book = await notes.FindBookForSharingAsync(id);
        if (book?.CreatedByUserId != current.Id)
            throw new BusinessException("便签本不存在", HttpStatusCode.NotFound);
        return book;
    }

    public Task<bool> InviteAsync(long id, string name) => unit.ExecuteAsync(async () =>
    {
        await OwnerBookAsync(id);
        var users = await identity.SearchSharedParticipantsAsync(current.Id, current.IsAdministrator, name.Trim(), true);
        var target = users.SingleOrDefault(x => string.Equals(x.UserName, name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (target == null || !long.TryParse(target.Id, out var user) || user == current.Id)
            throw new BusinessException("受邀账号不存在或不在可邀请范围内");
        var member = await members.MemberAsync(id, user);
        if (member?.Status is "pending" or "active") throw new BusinessException("该用户已加入或正在等待确认");
        if (member == null)
            await members.InsertAsync(new NoteBookMember { NotebookId = id, UserId = user, CreatedByUserId = current.Id });
        else await SetStatusAsync(member, "pending");
        return true;
    }, NotesRepository.WriteLock, catalog: true);

    public Task<object> InvitationsAsync() => members.InvitationsAsync(current.Id);

    public Task<bool> ReplyAsync(long id, bool accept) => unit.ExecuteAsync(async () =>
    {
        var member = await members.InvitationAsync(id, current.Id) ?? throw new BusinessException("邀请不存在或已处理");
        if (accept)
        {
            var book = await notes.FindBookForSharingAsync(member.NotebookId)
                ?? throw new BusinessException("共享便签本不可用");
            if (!book.IsShared && (book.CreatedByUserId is not long owner || await notes.MarkSharedAsync(book.Id, owner) == 0))
                throw new BusinessException("共享便签本不可用");
        }
        await SetStatusAsync(member, accept ? "active" : "rejected");
        return true;
    }, NotesRepository.WriteLock, catalog: true);

    public async Task<object> MembersAsync(long id)
    {
        await OwnerBookAsync(id);
        return await members.ListAsync(id);
    }

    public Task<bool> RemoveAsync(long id, long user) => unit.ExecuteAsync(async () =>
    {
        if (user != current.Id) await OwnerBookAsync(id);
        var member = await members.MemberAsync(id, user);
        if (member?.Status is not ("active" or "pending")) throw new BusinessException("成员或邀请不存在");
        await SetStatusAsync(member, "revoked");
        return true;
    }, NotesRepository.WriteLock, catalog: true);

    private async Task SetStatusAsync(NoteBookMember member, string status)
    {
        member.Status = status;
        member.UpdatedAt = DateTime.UtcNow;
        member.UpdateByUserId = current.Id;
        await members.SaveAsync(member);
    }
}
