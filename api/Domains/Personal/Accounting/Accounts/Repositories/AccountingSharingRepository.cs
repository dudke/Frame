using API.Domains.Personal.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Personal.Repositories;
public sealed class AccountingSharingRepository(DatabaseConnections connections, AccountingRepository accounting)
{
    private SqlSugarClient Db => connections.Catalog;
    public Task<PersonalAccount?> AccountAsync(long id) => Db.Queryable<PersonalAccount>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
    public Task<User?> UserAsync(string name) => Db.Queryable<User>().Where(x => x.NormalizedUserName == name && !x.IsDeleted && x.Enabled).FirstAsync();
    public Task<AccountingLedgerSpace?> SpaceAsync(long id) => Db.Queryable<AccountingLedgerSpace>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
    public Task<AccountingLedgerMember?> MemberAsync(long space, long user) => Db.Queryable<AccountingLedgerMember>().Where(x => x.SpaceId == space && x.UserId == user).FirstAsync();
    public Task<AccountingLedgerMember?> InvitationAsync(long id, long user) => Db.Queryable<AccountingLedgerMember>().Where(x => x.Id == id && x.UserId == user && !x.IsDeleted).FirstAsync();
    public async Task CreateSpaceAsync(PersonalAccount account, long owner)
    {
        if (await Db.Queryable<AccountingEntry>().Where(x => x.Kind == "transfer" && (x.AccountId == account.Id || x.ToAccountId == account.Id)).AnyAsync())
            throw new BusinessException("此账户存在跨账户转账，请先建立独立共享账本，避免共享其他私人账户的信息");
        var space = new AccountingLedgerSpace { AccountId = account.Id, OwnerUserId = owner, CreatedByUserId = owner, UpdatedAt = DateTime.UtcNow };
        await Db.Insertable(space).ExecuteCommandAsync();
        await Db.Insertable(new AccountingLedgerMember { SpaceId = space.Id, UserId = owner, Status = "active", CreatedByUserId = owner, UpdatedAt = DateTime.UtcNow }).ExecuteCommandAsync();
        await Db.Updateable<PersonalAccount>().SetColumns(x => new PersonalAccount { SharedSpaceId = space.Id, UpdatedAt = DateTime.UtcNow, UpdateByUserId = owner }).Where(x => x.Id == account.Id && !x.IsDeleted && x.SharedSpaceId == null).ExecuteCommandAsync();
        await Db.Updateable<AccountingEntry>().SetColumns(x => x.SharedSpaceId == space.Id).Where(x => x.AccountId == account.Id).ExecuteCommandAsync();
        account.SharedSpaceId = space.Id;
        var categories = await Db.Queryable<AccountingEntry>().Where(x => x.AccountId == account.Id && x.CategoryId != null).Select(x => x.CategoryId).Distinct().ToListAsync();
        foreach (var category in categories)
        {
            var shared = await accounting.CopyCategoryAsync(category!.Value, space.Id);
            await Db.Updateable<AccountingEntry>().SetColumns(x => x.CategoryId == shared).Where(x => x.AccountId == account.Id && x.CategoryId == category).ExecuteCommandAsync();
        }
    }
    public Task<int> AddAsync(AccountingLedgerMember row) => Db.Insertable(row).ExecuteCommandAsync();
    public Task<int> SaveAsync(AccountingLedgerMember row) => Db.Updateable(row).ExecuteCommandAsync();
    public async Task EndAsync(long space, long actor)
    {
        await Db.Updateable<AccountingLedgerSpace>().SetColumns(x => new AccountingLedgerSpace { EndedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
            .Where(x => x.Id == space && !x.IsDeleted && x.EndedAt == null).ExecuteCommandAsync();
        await Db.Updateable<AccountingLedgerMember>().SetColumns(x => new AccountingLedgerMember { Status = "ended", UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
            .Where(x => x.SpaceId == space && !x.IsDeleted && x.Status == "active").ExecuteCommandAsync();
        await Db.Updateable<AccountingLedgerMember>().SetColumns(x => new AccountingLedgerMember { Status = "revoked", UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
            .Where(x => x.SpaceId == space && !x.IsDeleted && x.Status == "pending").ExecuteCommandAsync();
    }
    public async Task<object> MembersAsync(long space) => await Db.Queryable<AccountingLedgerMember>().LeftJoin<User>((m,u) => m.UserId == u.Id)
        .Where((m,u) => m.SpaceId == space && !m.IsDeleted).OrderBy((m,u) => m.CreatedAt)
        .Select((m,u) => new { m.Id, m.UserId, m.Status, name = u.DisplayName, m.CreatedAt, m.UpdatedAt }).ToListAsync();
    public async Task<object> InvitationsAsync(long user) => await Db.Queryable<AccountingLedgerMember>()
        .InnerJoin<AccountingLedgerSpace>((m,s) => m.SpaceId == s.Id).InnerJoin<PersonalAccount>((m,s,a) => s.AccountId == a.Id)
        .InnerJoin<User>((m,s,a,u) => s.OwnerUserId == u.Id).Where((m,s,a,u) => m.UserId == user && m.Status == "pending" && !m.IsDeleted && !s.IsDeleted && !a.IsDeleted)
        .Select((m,s,a,u) => new { m.Id, accountName = a.Name, inviter = u.DisplayName, m.CreatedAt }).ToListAsync();
}
