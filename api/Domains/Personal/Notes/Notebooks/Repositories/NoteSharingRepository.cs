using API.Domains.Personal.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using SqlSugar;

namespace API.Domains.Personal.Repositories;

public sealed class NoteSharingRepository(DatabaseConnections connections)
{
    private SqlSugarClient Db => connections.Catalog;
    private ISugarQueryable<NoteBookMember> Members() => Db.Queryable<NoteBookMember>().Where(x => !x.IsDeleted);

    public Task<NoteBookMember?> MemberAsync(long notebook, long user) =>
        Members().Where(x => x.NotebookId == notebook && x.UserId == user).FirstAsync()!;

    public Task<NoteBookMember?> InvitationAsync(long id, long user) =>
        Members().Where(x => x.Id == id && x.UserId == user && x.Status == "pending").FirstAsync()!;

    public Task<int> InsertAsync(NoteBookMember member) => Db.Insertable(member).ExecuteCommandAsync();

    public Task<int> SaveAsync(NoteBookMember member) => Db.Updateable(member)
        .UpdateColumns(x => new { x.Status, x.UpdatedAt, x.UpdateByUserId }).ExecuteCommandAsync();

    public async Task<object> ListAsync(long notebook) => await Members()
        .InnerJoin<User>((m, u) => m.UserId == u.Id)
        .Where((m, u) => m.NotebookId == notebook && (m.Status == "pending" || m.Status == "active"))
        .Select((m, u) => new { m.UserId, u.UserName, u.DisplayName, m.Status }).ToListAsync();

    public async Task<object> InvitationsAsync(long user) => await Members()
        .InnerJoin<PersonalNotebook>((m, b) => m.NotebookId == b.Id)
        .Where((m, b) => m.UserId == user && m.Status == "pending" && !b.IsDeleted)
        .Select((m, b) => new { m.Id, NotebookName = b.Name, b.CreatedByUserId }).ToListAsync();
}
