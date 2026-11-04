using API.Authentication.Repositories;
using API.Domains.Personal.Repositories;
using API.Domains.Personal.Chat.Entities;
using API.Infrastructure;
using System.Security.Cryptography;
using System.Text;
namespace API.Domains.Personal.Chat.Repositories;
/// <summary>长连接每次推送前重新验证会话 账号权限和成员关系 使用持久化版本跨实例发现变化</summary>
public sealed class ChatAccessRepository(IdentityRepository identity, API.Domains.SystemManagement.Repositories.AuthorizationRepository permissions, DatabaseConnections connections)
{
    /// <summary>聊天访问权限：检查聊天连接授权是否仍然有效。</summary>
    /// <param name="entry">聊天连接记录。</param>
    /// <returns>操作结果。</returns>
    public async Task<(bool Session, bool Permission)> Allowed(ChatConnection entry)
    {
        var session = await identity.ValidateSessionAsync(entry.User, entry.Session, entry.Organization, entry.Stamp);
        if (session == null) return (false, false);
        var menus = await permissions.AccountMenusAsync(entry.User, session.IsAdministrator,entry.Organization);
        return (true, menus.Any(x => x.PermissionCode == "chat-messages:read" || x.PermissionCode == "chat-contacts:read"));
    }
    /// <summary>聊天访问权限：读取聊天授权快照。</summary>
    /// <param name="user">用户标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<string> Snapshot(long user)
    {
        var db = connections.Catalog;
        var members = await db.Queryable<ChatMember>().Where(x => x.OwnerUserId == user && !x.IsDeleted
                && SqlSugar.SqlFunc.Subqueryable<ChatConversation>().Where(c => c.Id == x.ConversationId && !c.IsDeleted
                    && (c.LowUserId == user || c.HighUserId == user)).Any())
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.Version }).ToListAsync();
        var versions = new List<string>();
        foreach (var member in members)
        {
            versions.Add("m:" + member.Id + ":" + member.Version);
        }
        foreach (var row in await db.Queryable<ChatContactRequest>().Where(x => x.OwnerUserId == user || x.RecipientId == user).OrderBy(x => x.Id).Select(x => new { x.Id, x.Version }).ToListAsync()) versions.Add("r:" + row.Id + ":" + row.Version);
        foreach (var row in await db.Queryable<ChatContact>().Where(x => x.LowUserId == user || x.HighUserId == user).OrderBy(x => x.Id).Select(x => new { x.Id, x.Version }).ToListAsync()) versions.Add("c:" + row.Id + ":" + row.Version);
        foreach (var row in await db.Queryable<ChatBlock>().Where(x => x.OwnerUserId == user || x.TargetUserId == user).OrderBy(x => x.Id).Select(x => new { x.Id, x.Version }).ToListAsync()) versions.Add("b:" + row.Id + ":" + row.Version);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("|", versions))));
    }
}
