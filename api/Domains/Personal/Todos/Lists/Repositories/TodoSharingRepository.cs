using API.Domains.Personal.Repositories;
using API.Domains.Personal.Todos.Entities;
using API.Domains.SystemManagement.Entities;
using SqlSugar;

namespace API.Domains.Personal.Todos.Repositories;

public sealed class TodoSharingRepository(AccountFeatureRepository store)
{
    private SqlSugarClient Db => store.Db;
    private ISugarQueryable<TodoListMember> Members() => Db.Queryable<TodoListMember>().Where(x => !x.IsDeleted);

    public Task<TodoListMember?> MemberAsync(long list, long user) =>
        Members().Where(x => x.ListId == list && x.UserId == user).FirstAsync()!;

    public Task<TodoListMember?> InvitationAsync(long id, long user) =>
        Members().Where(x => x.Id == id && x.UserId == user && x.Status == "pending").FirstAsync()!;

    public Task InsertAsync(TodoListMember member) => store.Insert(member);

    public Task SaveAsync(TodoListMember member) => store.Save(member);

    public async Task<object> ListAsync(long list) => await Members()
        .InnerJoin<User>((m, u) => m.UserId == u.Id)
        .Where((m, u) => m.ListId == list && (m.Status == "pending" || m.Status == "active"))
        .Select((m, u) => new { m.UserId, u.UserName, u.DisplayName, m.Status }).ToListAsync();

    public async Task<object> InvitationsAsync(long user) => await Members()
        .InnerJoin<TodoList>((m, b) => m.ListId == b.Id)
        .Where((m, b) => m.UserId == user && m.Status == "pending" && !b.IsDeleted)
        .Select((m, b) => new { m.Id, ListName = b.Name, b.OwnerUserId }).ToListAsync();
}
