using API.Domains.Games.Entities;
using API.Domains.Personal.Repositories;
using API.Domains.Personal.Chat.Repositories;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Games.Repositories;
/// <summary>在线五子棋数据访问</summary>
/// <param name="store">个人功能数据仓储。</param>
/// <param name="contacts">聊天联系人仓储。</param>
/// <param name="permissions">个人授权仓储。</param>
public sealed class GomokuOnlineRepository(AccountFeatureRepository store, ChatRepository contacts, API.Domains.SystemManagement.Repositories.AuthorizationRepository permissions)
{
    /// <summary>个人功能数据仓储。</summary>
    public AccountFeatureRepository Store => store;
    /// <summary>在线五子棋：查询当前用户可访问的对局。</summary>
    /// <returns>操作结果。</returns>
    public ISugarQueryable<GomokuMatch> Accessible() => store.Db.Queryable<GomokuMatch>().Where(x=>!x.IsDeleted&&(x.OwnerUserId==store.Actor||x.OpponentId==store.Actor));
    /// <summary>在线五子棋：读取详情。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<GomokuMatch> Get(long id) => AccountFeatureRepository.Utc(await Accessible().Where(x=>x.Id==id).FirstAsync()) ?? throw new BusinessException("对局不存在或无权访问",HttpStatusCode.NotFound);
    /// <summary>在线五子棋：检查目标用户是否具备对局资格。</summary>
    /// <param name="other">另一方用户标识。</param>
    public async Task Eligible(long other)
    {
        await contacts.RequireContact(other);
        var account=await contacts.Account(other);
        var allowed=await permissions.AccountMenusAsync(other,account.IsAdministrator);
        if(!allowed.Any(x=>x.PermissionCode=="games-gomoku:read")||!allowed.Any(x=>x.PermissionCode=="games-gomoku:play"))throw new BusinessException("好友尚未开通五子棋游戏权限");
    }
    /// <summary>在线五子棋：检查对局是否存在。</summary>
    /// <param name="other">另一方用户标识。</param>
    /// <returns>操作结果。</returns>
    public Task<bool> Exists(long other) => Accessible().Where(x=>(x.OwnerUserId==other||x.OpponentId==other)&&(x.Status=="active"||x.Status=="pending"&&x.ExpiresAt>DateTime.UtcNow)).AnyAsync();
    public async Task<object> Invitations() => await store.Db.Queryable<GomokuMatch>()
        .InnerJoin<API.Domains.SystemManagement.Entities.User>((m, u) => m.OwnerUserId == u.Id)
        .Where((m, u) => !m.IsDeleted && m.OpponentId == store.Actor && m.Status == "pending" && m.ExpiresAt > DateTime.UtcNow)
        .OrderBy((m, u) => m.CreatedAt, OrderByType.Desc)
        .Select((m, u) => new { m.Id, m.Version, name = u.DisplayName, m.ExpiresAt }).Take(100).ToListAsync();
    /// <summary>在线五子棋：构造对局展示数据。</summary>
    /// <param name="row">数据记录。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> View(GomokuMatch row)
    {
        var other=row.OwnerUserId==store.Actor?row.OpponentId:row.OwnerUserId;
        var name=await store.Db.Queryable<API.Domains.SystemManagement.Entities.User>().Where(x=>x.Id==other).Select(x=>x.DisplayName).FirstAsync();
        return new {row.Id,row.Version,status=row.Status=="pending"&&row.ExpiresAt<=DateTime.UtcNow?"expired":row.Status,
            opponentName=name??"",opponentId=other,myColor=row.OwnerUserId==store.Actor?1:2,incoming=row.OpponentId==store.Actor,
            cells=GameRulesGomoku.Cells(row.Cells),row.Moves,row.Winner,row.LastIndex,row.StartedAt,row.EndedAt,row.ExpiresAt};
    }
    /// <summary>在线五子棋：读取列表。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> List(int page,int size)
    {
        AccountFeatureRepository.Page(page,size);var query=Accessible();
        // 列表不携带每盘 225 格棋盘 也不逐盘读取完整账号 选中时再读取详情
        var rows=await query.OrderBy(x=>x.CreatedAt,OrderByType.Desc).OrderBy(x=>x.Id,OrderByType.Desc)
            .Select(x=>new {x.Id,x.Version,x.OwnerUserId,x.OpponentId,x.Status,x.ExpiresAt}).ToPageListAsync(page,size);
        var opponents=rows.Select(x=>x.OwnerUserId==store.Actor?x.OpponentId:x.OwnerUserId).Distinct().ToArray();
        var names=opponents.Length==0?new Dictionary<long,string>():(await store.Db.Queryable<API.Domains.SystemManagement.Entities.User>()
            .Where(x=>opponents.Contains(x.Id)).Select(x=>new{x.Id,x.DisplayName}).ToListAsync()).ToDictionary(x=>x.Id,x=>x.DisplayName);
        var now=DateTime.UtcNow;
        var items=rows.Select(row=>new {row.Id,row.Version,status=row.Status=="pending"&&API.Tools.Common.UtcTime.FromDatabase(row.ExpiresAt)<=now?"expired":row.Status,
            opponentName=names.GetValueOrDefault(row.OwnerUserId==store.Actor?row.OpponentId:row.OwnerUserId,""),
            opponentId=row.OwnerUserId==store.Actor?row.OpponentId:row.OwnerUserId,incoming=row.OpponentId==store.Actor});
        return new {items,total=await query.CountAsync()};
    }
    /// <summary>在线五子棋：保存业务历史快照。</summary>
    /// <param name="row">数据记录。</param>
    public async Task Record(GomokuMatch row)
    {
        var ended=row.EndedAt!.Value;var started=row.StartedAt!.Value;var duration=(int)Math.Clamp((ended-started).TotalSeconds,0,int.MaxValue);
        foreach(var owner in new[]{row.OwnerUserId,row.OpponentId})
        {
            // 每位参与者有独立个人存档 双方记录在同一事务中生成
            var session=new GameSession{OwnerUserId=owner,Game="gomoku",StartedAt=started,EndedAt=ended,Moves=row.Moves,DurationSeconds=duration,
                Board=System.Text.Json.JsonSerializer.Serialize(new{game="gomoku",rulesVersion=1,cells=GameRulesGomoku.Cells(row.Cells),steps=GameRulesGomoku.Steps(row.Cells),matchId=row.Id.ToString(),myColor=owner==row.OwnerUserId?1:2,online=true})};
            await store.Insert(session);
            await store.Insert(new GameRecord{OwnerUserId=owner,SessionId=session.Id,Game="gomoku",RulesVersion=1,StartedAt=started,EndedAt=ended,Moves=row.Moves,DurationSeconds=duration,Result=row.Winner==1?"black":row.Winner==2?"white":"draw",ClientReported=false});
        }
    }
}
