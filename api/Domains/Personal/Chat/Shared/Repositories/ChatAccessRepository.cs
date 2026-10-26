using API.Authentication.Repositories;
using API.Domains.Personal.Repositories;
using API.Domains.Personal.Chat.Entities;
using API.Infrastructure;
using System.Security.Cryptography;
using System.Text;
namespace API.Domains.Personal.Chat.Repositories;
/// <summary>长连接每次推送前重新验证会话、账号权限和成员关系，使用持久化版本跨实例发现变化。</summary>
public sealed class ChatAccessRepository(IdentityRepository identity, PersonalAuthorizationRepository permissions, DatabaseConnections connections)
{
    public async Task<(bool Session, bool Permission)> Allowed(ChatConnection entry)
    {
        var session = await identity.ValidateSessionAsync(entry.User, entry.Session, entry.Organization, entry.Stamp);
        if (session == null) return (false, false);
        var menus = await permissions.MenusAsync(entry.User, session.IsAdministrator);
        return (true, menus.Any(x => x.PermissionCode == "chat-messages:read"));
    }
    public async Task<string> Snapshot(long user)
    {
        var db = connections.Catalog;
        var members = await db.Queryable<ChatMember>().Where(x => x.OwnerUserId == user && !x.IsDeleted).OrderBy(x => x.Id).ToListAsync();
        var versions = new List<string>();
        foreach (var member in members)
        {
            if (!await db.Queryable<ChatConversation>().Where(x => x.Id == member.ConversationId && !x.IsDeleted && (x.LowUserId == user || x.HighUserId == user)).AnyAsync()) continue;
            versions.Add("m:" + member.Id + ":" + member.Version);
        }
        foreach (var row in await db.Queryable<ChatContactRequest>().Where(x => x.OwnerUserId == user || x.RecipientId == user).OrderBy(x => x.Id).ToListAsync()) versions.Add("r:" + row.Id + ":" + row.Version);
        foreach (var row in await db.Queryable<ChatContact>().Where(x => x.LowUserId == user || x.HighUserId == user).OrderBy(x => x.Id).ToListAsync()) versions.Add("c:" + row.Id + ":" + row.Version);
        foreach (var row in await db.Queryable<ChatBlock>().Where(x => x.OwnerUserId == user || x.TargetUserId == user).OrderBy(x => x.Id).ToListAsync()) versions.Add("b:" + row.Id + ":" + row.Version);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("|", versions))));
    }
}
