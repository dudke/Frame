using API.Authentication.Services;
using API.Authentication.Repositories;
using API.Common.Repositories;
using API.Domains.Personal.Entities;
using API.Domains.Personal.Repositories;
using API.Tools.Common;
namespace API.Domains.Personal.Services;
/// <summary>权限和成员关系双重校验 退出后保留共同记录与审计</summary>
public sealed class AccountingSharingService(AccountingSharingRepository repository, DatabaseUnitOfWork unit, CurrentUser current, IdentityRepository identity)
{
    public Task<List<SharedParticipant>> UsersAsync(string keyword) => identity.SearchSharedParticipantsAsync(current.Id, current.IsAdministrator, keyword);
    private async Task<(PersonalAccount Account, AccountingLedgerSpace? Space)> Access(long id, bool owner = false)
    {
        var account = await repository.AccountAsync(id) ?? throw new BusinessException("账本不存在", HttpStatusCode.NotFound);
        var space = account.SharedSpaceId is long sid ? await repository.SpaceAsync(sid) : null;
        if (account.SharedSpaceId != null && space == null) throw new BusinessException("共享空间不可用");
        if (space == null ? account.CreatedByUserId != current.Id : owner ? space.OwnerUserId != current.Id : space.OwnerUserId != current.Id && (space.EndedAt != null || (await repository.MemberAsync(space.Id, current.Id)) is not { Status: "active", IsDeleted: false }))
            throw new BusinessException("无权访问账本", HttpStatusCode.Forbidden);
        return (account, space);
    }
    /// <summary>共享账本：发出邀请。</summary>
    /// <param name="id">标识。</param>
    /// <param name="name">名称。</param>
    /// <returns>操作结果。</returns>
    public Task<object> InviteAsync(long id, string name) => unit.ExecuteAsync<object>(async () =>
    {
        var (account, space) = await Access(id, true);
        var target = await repository.UserAsync((name ?? "").Trim().ToUpperInvariant()) ?? throw new BusinessException("受邀账号不存在或不可用");
        if (!(await identity.SearchSharedParticipantsAsync(current.Id, current.IsAdministrator, name, true)).Any(x => x.Id == target.Id.ToString())) throw new BusinessException("受邀账号不存在或不在可邀请范围内");
        if (target.Id == current.Id) throw new BusinessException("不能邀请自己");
        if (space == null) { await repository.CreateSpaceAsync(account, current.Id); space = await repository.SpaceAsync(account.SharedSpaceId!.Value); }
        if (space!.EndedAt != null) await repository.ReopenAsync(space.Id, current.Id);
        var row = await repository.MemberAsync(space!.Id, target.Id);
        if (row?.Status is "active" or "pending") throw new BusinessException("该用户已加入或正在等待确认");
        if (row == null) await repository.AddAsync(new AccountingLedgerMember { SpaceId = space.Id, UserId = target.Id, CreatedByUserId = current.Id, UpdatedAt = DateTime.UtcNow });
        else { row.Status = "pending"; row.IsDeleted = false; row.UpdatedAt = DateTime.UtcNow; row.UpdateByUserId = current.Id; await repository.SaveAsync(row); }
        return new { account.Id, sharedSpaceId = space.Id.ToString() };
    }, "accounting:platform", catalog: true);
    /// <summary>共享账本：读取成员列表。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> MembersAsync(long id) { var (_, space) = await Access(id); return new { ownerUserId = space?.OwnerUserId.ToString() ?? current.Id.ToString(), endedAt = space?.EndedAt, members = space == null ? (object)Array.Empty<object>() : await repository.MembersAsync(space.Id) }; }
    /// <summary>共享账本：读取收到的共享邀请。</summary>
    /// <returns>操作结果。</returns>
    public Task<object> InvitationsAsync() => repository.InvitationsAsync(current.Id);
    /// <summary>共享账本：答复共享邀请。</summary>
    /// <param name="id">标识。</param>
    /// <param name="accept">是否接受申请。</param>
    /// <returns>操作结果。</returns>
    public Task<bool> ReplyAsync(long id, bool accept) => unit.ExecuteAsync(async () =>
    {
        var row = await repository.InvitationAsync(id, current.Id) ?? throw new BusinessException("邀请不存在");
        if (row.Status != "pending") throw new BusinessException("邀请已处理");
        var space = await repository.SpaceAsync(row.SpaceId) ?? throw new BusinessException("共享空间不存在");
        if (space.EndedAt != null) throw new BusinessException("没有该操作的权限", HttpStatusCode.Forbidden);
        if (await repository.AccountAsync(space.AccountId) == null) throw new BusinessException("账本不存在");
        row.Status = accept ? "active" : "rejected"; row.UpdatedAt = DateTime.UtcNow; row.UpdateByUserId = current.Id;
        await repository.SaveAsync(row); return true;
    }, "accounting:platform", catalog: true);
    /// <summary>共享账本：移除成员或联系人。</summary>
    /// <param name="id">标识。</param>
    /// <param name="user">用户标识。</param>
    /// <returns>操作结果。</returns>
    public Task<bool> RemoveAsync(long id, long user) => unit.ExecuteAsync(async () =>
    {
        var (_, space) = await Access(id, user != current.Id);
        if (space == null) throw new BusinessException("共享空间不存在");
        var row = await repository.MemberAsync(space.Id, user) ?? throw new BusinessException("成员不存在");
        if (row.Status == "pending") { row.Status = "revoked"; row.UpdatedAt = DateTime.UtcNow; row.UpdateByUserId = current.Id; await repository.SaveAsync(row); return true; }
        if (row.Status == "ended" && space.EndedAt != null) return true;
        if (row.Status != "active") throw new BusinessException("成员不存在");
        await repository.EndAsync(space.Id, current.Id); return true;
    }, "accounting:platform", catalog: true);
}
