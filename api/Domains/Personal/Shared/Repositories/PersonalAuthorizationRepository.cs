using API.Common.Services;
using API.Domains.Personal.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using SqlSugar;
namespace API.Domains.Personal.Repositories;

/// <summary>平台个人功能授权；每次请求读取有效角色与菜单按钮，不使用组织授权。</summary>
public sealed class PersonalAuthorizationRepository(DatabaseConnections connections)
{
    public static bool IsPersonalPermission(string code) => code.StartsWith("notes:", StringComparison.Ordinal)
        || code.StartsWith("notebooks:", StringComparison.Ordinal) || code.StartsWith("note-history:", StringComparison.Ordinal) || code.StartsWith("accounting:", StringComparison.Ordinal)
        || code.StartsWith("accounting-", StringComparison.Ordinal) || code.StartsWith("couple:", StringComparison.Ordinal)
        || code.StartsWith("couple-", StringComparison.Ordinal) || code.StartsWith("todos-", StringComparison.Ordinal) || code.StartsWith("chat-", StringComparison.Ordinal) || code.StartsWith("games-", StringComparison.Ordinal);

    public static List<Menu> Definitions()
    {
        var all = DatabaseSeeder.CreateMenus(0).ToList();
        var ids = all.Where(x => (x.Code == "personal" || x.Code == "games")).Select(x => x.Id).ToHashSet();
        var count = -1;
        while (count != ids.Count)
        {
            count = ids.Count;
            foreach (var menu in all.Where(x => x.ParentId != null && ids.Contains(x.ParentId.Value))) ids.Add(menu.Id);
        }
        var rows = all.Where(x => ids.Contains(x.Id) && x.Code != "couple-memo").ToList();
        // 定义中的雪花 ID 每次生成不同；导航使用稳定的代码摘要标识。
        var stable = rows.ToDictionary(x => x.Id, x => StableId(x.Code));
        foreach (var row in rows) { row.Id = stable[row.Id]; row.ParentId = row.ParentId is long parent && stable.TryGetValue(parent, out var id) ? id : null; row.OrganizationId = null; }
        return rows;
    }
    private static long StableId(string code)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("personal-menu:" + code));
        return -(System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(bytes) & long.MaxValue) - 1;
    }
    public async Task<List<Menu>> MenusAsync(long user, bool administrator = false)
    {
        if (administrator) return Definitions();
        var db = connections.Catalog;
        var roles = await db.Queryable<PersonalRole>().Where(x => !x.IsDeleted && x.Enabled && SqlFunc.Subqueryable<PersonalUserRole>()
            .Where(link => !link.IsDeleted && link.RoleId == x.Id && link.UserId == user).Any()).Select(x => x.Id).ToListAsync();
        var codes = await db.Queryable<PersonalRoleMenu>().Where(x => !x.IsDeleted && roles.Contains(x.RoleId)).Select(x => x.MenuCode).ToListAsync();
        return Definitions().Where(x => x.Enabled && !x.IsDeleted && codes.Contains(x.Code)).ToList();
    }
    public async Task<object> AccessAsync(long user) => new
    {
        menus = Definitions().Select(x => new { x.Id, x.Code, x.Name, x.ParentId, x.PermissionCode, x.Kind }),
        assigned = (await MenusAsync(user)).Select(x => x.Code),
        grants = await connections.Catalog.Queryable<PersonalReadGrant>().LeftJoin<User>((g,u)=>g.OwnerUserId==u.Id).Where((g,u) => g.ReaderUserId == user && !g.IsDeleted)
            .Select((g,u) => new { g.OwnerUserId, g.Resource, g.Enabled, ownerName = u.DisplayName, userName = u.UserName }).ToListAsync()
    };
    public async Task<object> TargetsAsync(string name)
    {
        var normalized = (name ?? "").Trim().ToUpperInvariant();
        return await connections.Catalog.Queryable<User>().Where(x => !x.IsDeleted && x.Enabled && normalized != "" && x.NormalizedUserName == normalized)
            .Select(x => new { x.Id, name = x.DisplayName }).Take(1).ToListAsync();
    }
    private async Task EnsureAccount(long user)
    {
        if (user <= 0 || !await connections.Catalog.Queryable<User>().Where(x => x.Id == user && !x.IsDeleted).AnyAsync())
            throw new API.Tools.Common.BusinessException("账号不可用");
    }
    public async Task SaveReadAsync(API.Domains.Personal.Dtos.PersonalAccessInput input, long actor)
    {
        if (input.Resource is not ("notes" or "accounting") || input.ReaderUserId == input.OwnerUserId) throw new API.Tools.Common.BusinessException("查看对象无效");
        await EnsureAccount(input.ReaderUserId); await EnsureAccount(input.OwnerUserId);
        var db = connections.Catalog;
        var row = await db.Queryable<PersonalReadGrant>().Where(x => x.ReaderUserId == input.ReaderUserId && x.OwnerUserId == input.OwnerUserId && x.Resource == input.Resource).FirstAsync();
        if (row == null)
            await db.Insertable(new PersonalReadGrant { ReaderUserId = input.ReaderUserId, OwnerUserId = input.OwnerUserId, Resource = input.Resource, Enabled = input.Enabled, CreatedByUserId = actor }).ExecuteCommandAsync();
        else await db.Updateable<PersonalReadGrant>().SetColumns(x => new PersonalReadGrant { Enabled = input.Enabled, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor }).Where(x => x.Id == row.Id).ExecuteCommandAsync();
    }
    public async Task SaveRoleAsync(API.Domains.Personal.Dtos.PersonalRoleInput input, long actor)
    {
        await EnsureAccount(input.UserId);
        var definitions = Definitions();
        if (input.MenuCodes == null || input.MenuCodes.Length > definitions.Count || input.MenuCodes.Distinct().Count() != input.MenuCodes.Length
            || input.MenuCodes.Any(code => !definitions.Any(x => x.Code == code))) throw new API.Tools.Common.BusinessException("没有该操作的权限");
        var db = connections.Catalog;
        var role = await db.Queryable<PersonalRole>().Where(x => x.Code == "account_" + input.UserId).FirstAsync();
        if (role == null)
        {
            role = new PersonalRole { Code = "account_" + input.UserId, Enabled = input.Enabled, CreatedByUserId = actor };
            await db.Insertable(role).ExecuteCommandAsync();
        }
        else { role.Enabled = input.Enabled; role.UpdatedAt = DateTime.UtcNow; role.UpdateByUserId = actor; await db.Updateable(role).ExecuteCommandAsync(); }
        await db.Updateable<PersonalUserRole>().SetColumns(x => new PersonalUserRole { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor }).Where(x => x.UserId == input.UserId && !x.IsDeleted).ExecuteCommandAsync();
        await db.Insertable(new PersonalUserRole { UserId = input.UserId, RoleId = role.Id, CreatedByUserId = actor }).ExecuteCommandAsync();
        await db.Updateable<PersonalRoleMenu>().SetColumns(x => new PersonalRoleMenu { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor }).Where(x => x.RoleId == role.Id && !x.IsDeleted).ExecuteCommandAsync();
        var selected = definitions.Where(x => input.MenuCodes.Contains(x.Code)).ToList();
        // 维护导航父节点，但不为其隐式补充其他按钮。
        foreach (var row in selected.ToArray())
        {
            var parent = row.ParentId;
            while (parent is long id) { var entry = definitions.Single(x => x.Id == id); if (!selected.Any(x => x.Code == entry.Code)) selected.Add(entry); parent = entry.ParentId; }
        }
        if (selected.Count > 0) await db.Insertable(selected.Select(x => new PersonalRoleMenu { RoleId = role.Id, MenuCode = x.Code, CreatedByUserId = actor }).ToArray()).ExecuteCommandAsync();
    }
    public static async Task AssignBasicAsync(SqlSugarClient db, long user)
    {
        await DatabaseFactory.LockTransactionAsync(db, "personal:authorization");
        await DatabaseFactory.LockTransactionAsync(db, "personal:basic-role");
        var role = await db.Queryable<PersonalRole>().Where(x => x.Code == "personal_basic_v2").FirstAsync();
        if (role == null)
        {
            role = new PersonalRole { Code = "personal_basic_v2" };
            await db.Insertable(role).ExecuteCommandAsync();
            var menus = Definitions().Where(x => !x.PermissionCode.EndsWith(":view-others", StringComparison.Ordinal));
            await db.Insertable(menus.Select(x => new PersonalRoleMenu { RoleId = role.Id, MenuCode = x.Code }).ToArray()).ExecuteCommandAsync();
        }
        // 已撤销的角色关联不会被登录或重试恢复。
        if (!await db.Queryable<PersonalUserRole>().Where(x => x.UserId == user).AnyAsync())
            await db.Insertable(new PersonalUserRole { UserId = user, RoleId = role.Id, CreatedByUserId = user }).ExecuteCommandAsync();
    }
}
