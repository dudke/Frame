using API.Domains.Personal.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using SqlSugar;
namespace API.Domains.Personal.Repositories;
/// <summary>共享账本数据访问</summary>
/// <param name="connections">数据库连接集合。</param>
public sealed class AccountingSharingRepository(DatabaseConnections connections)
{
    private SqlSugarClient Db => connections.Catalog;
    /// <summary>共享账本：读取账户信息。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<PersonalAccount?> AccountAsync(long id) => await Db.Queryable<PersonalAccount>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
    /// <summary>共享账本：按账号读取用户。</summary>
    /// <param name="name">名称。</param>
    /// <returns>操作结果。</returns>
    public async Task<User?> UserAsync(string name) => await Db.Queryable<User>().Where(x => x.NormalizedUserName == name && !x.IsDeleted && x.Enabled).FirstAsync();
    /// <summary>共享账本：读取共享空间。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<AccountingLedgerSpace?> SpaceAsync(long id) => await Db.Queryable<AccountingLedgerSpace>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
    /// <summary>共享账本：读取指定成员。</summary>
    /// <param name="space">共享空间标识。</param>
    /// <param name="user">用户标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<AccountingLedgerMember?> MemberAsync(long space, long user) => await Db.Queryable<AccountingLedgerMember>().Where(x => x.SpaceId == space && x.UserId == user).FirstAsync();
    /// <summary>共享账本：读取指定邀请。</summary>
    /// <param name="id">标识。</param>
    /// <param name="user">用户标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<AccountingLedgerMember?> InvitationAsync(long id, long user) => await Db.Queryable<AccountingLedgerMember>().Where(x => x.Id == id && x.UserId == user && !x.IsDeleted).FirstAsync();
    /// <summary>共享账本：创建共享账本空间。</summary>
    /// <param name="account">记账账户。</param>
    /// <param name="owner">所有者用户标识。</param>
    public async Task CreateSpaceAsync(PersonalAccount account, long owner)
    {
        var space = new AccountingLedgerSpace { AccountId = account.Id, OwnerUserId = owner, CreatedByUserId = owner, UpdatedAt = DateTime.UtcNow };
        await Db.Insertable(space).ExecuteCommandAsync();
        await Db.Insertable(new AccountingLedgerMember { SpaceId = space.Id, UserId = owner, Status = "active", CreatedByUserId = owner, UpdatedAt = DateTime.UtcNow }).ExecuteCommandAsync();
        await Db.Updateable<PersonalAccount>().SetColumns(x => new PersonalAccount { SharedSpaceId = space.Id, UpdatedAt = DateTime.UtcNow, UpdateByUserId = owner }).Where(x => x.Id == account.Id && !x.IsDeleted && x.SharedSpaceId == null).ExecuteCommandAsync();
        // 转账保留原始归属，其他成员通过账本权限读取受限摘要。
        await Db.Updateable<AccountingEntry>().SetColumns(x => x.SharedSpaceId == space.Id)
            .Where(x => !x.IsDeleted && x.Kind != "transfer" && x.AccountId == account.Id).ExecuteCommandAsync();
        account.SharedSpaceId = space.Id;
    }
    /// <summary>共享账本：添加记录。</summary>
    /// <param name="row">数据记录。</param>
    /// <returns>操作结果。</returns>
    public Task<int> AddAsync(AccountingLedgerMember row) => Db.Insertable(row).ExecuteCommandAsync();
    /// <summary>共享账本：保存数据。</summary>
    /// <param name="row">数据记录。</param>
    /// <returns>操作结果。</returns>
    public Task<int> SaveAsync(AccountingLedgerMember row) => Db.Updateable(row).ExecuteCommandAsync();
    /// <summary>创建者重新发起共享时恢复空间及创建者的成员状态。</summary>
    public async Task ReopenAsync(long space, long owner)
    {
        await Db.Updateable<AccountingLedgerSpace>()
            .SetColumns(x => x.EndedAt == null)
            .SetColumns(x => x.UpdatedAt == DateTime.UtcNow)
            .SetColumns(x => x.UpdateByUserId == owner)
            .Where(x => x.Id == space && x.OwnerUserId == owner && !x.IsDeleted).ExecuteCommandAsync();
        await Db.Updateable<AccountingLedgerMember>()
            .SetColumns(x => x.Status == "active")
            .SetColumns(x => x.IsDeleted == false)
            .SetColumns(x => x.UpdatedAt == DateTime.UtcNow)
            .SetColumns(x => x.UpdateByUserId == owner)
            .Where(x => x.SpaceId == space && x.UserId == owner).ExecuteCommandAsync();
    }
    /// <summary>共享账本：结束成员共享关系。</summary>
    /// <param name="space">共享空间标识。</param>
    /// <param name="actor">当前操作者。</param>
    public async Task EndAsync(long space, long actor)
    {
        await Db.Updateable<AccountingLedgerSpace>().SetColumns(x => new AccountingLedgerSpace { EndedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
            .Where(x => x.Id == space && !x.IsDeleted && x.EndedAt == null).ExecuteCommandAsync();
        await Db.Updateable<AccountingLedgerMember>().SetColumns(x => new AccountingLedgerMember { Status = "ended", UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
            .Where(x => x.SpaceId == space && !x.IsDeleted && x.Status == "active").ExecuteCommandAsync();
        await Db.Updateable<AccountingLedgerMember>().SetColumns(x => new AccountingLedgerMember { Status = "revoked", UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
            .Where(x => x.SpaceId == space && !x.IsDeleted && x.Status == "pending").ExecuteCommandAsync();
    }
    /// <summary>共享账本：读取成员列表。</summary>
    /// <param name="space">共享空间标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> MembersAsync(long space) => await Db.Queryable<AccountingLedgerMember>().LeftJoin<User>((m,u) => m.UserId == u.Id)
        .Where((m,u) => m.SpaceId == space && !m.IsDeleted).OrderBy((m,u) => m.CreatedAt)
        .Select((m,u) => new { m.Id, m.UserId, m.Status, name = u.DisplayName, m.CreatedAt, m.UpdatedAt }).ToListAsync();
    /// <summary>共享账本：读取收到的共享邀请。</summary>
    /// <param name="user">用户标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> InvitationsAsync(long user) => await Db.Queryable<AccountingLedgerMember>()
        .InnerJoin<AccountingLedgerSpace>((m,s) => m.SpaceId == s.Id).InnerJoin<PersonalAccount>((m,s,a) => s.AccountId == a.Id)
        .InnerJoin<User>((m,s,a,u) => s.OwnerUserId == u.Id).Where((m,s,a,u) => m.UserId == user && m.Status == "pending" && !m.IsDeleted && !s.IsDeleted && !a.IsDeleted)
        .Select((m,s,a,u) => new { m.Id, accountName = a.Name, inviter = u.DisplayName, m.CreatedAt }).ToListAsync();
}
