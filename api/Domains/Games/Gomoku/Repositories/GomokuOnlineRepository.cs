using API.Domains.Games.Entities;
using API.Domains.Personal.Repositories;
using API.Domains.Personal.Chat.Repositories;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Games.Repositories;
public sealed class GomokuOnlineRepository(AccountFeatureRepository store, ChatRepository contacts, PersonalAuthorizationRepository permissions)
{
    public AccountFeatureRepository Store => store;
    public ISugarQueryable<GomokuMatch> Accessible() => store.Db.Queryable<GomokuMatch>().Where(x=>!x.IsDeleted&&(x.OwnerUserId==store.Actor||x.OpponentId==store.Actor));
    public async Task<GomokuMatch> Get(long id) => AccountFeatureRepository.Utc(await Accessible().Where(x=>x.Id==id).FirstAsync()) ?? throw new BusinessException("对局不存在或无权访问",HttpStatusCode.NotFound);
    public async Task Eligible(long other)
    {
        await contacts.RequireContact(other);
        var account=await contacts.Account(other);
        var allowed=await permissions.MenusAsync(other,account.IsAdministrator);
        if(!allowed.Any(x=>x.PermissionCode=="games-gomoku:read")||!allowed.Any(x=>x.PermissionCode=="games-gomoku:play"))throw new BusinessException("好友尚未开通五子棋游戏权限");
    }
    public Task<bool> Exists(long other) => Accessible().Where(x=>(x.OwnerUserId==other||x.OpponentId==other)&&(x.Status=="active"||x.Status=="pending"&&x.ExpiresAt>DateTime.UtcNow)).AnyAsync();
    public async Task<object> View(GomokuMatch row)
    {
        var other=row.OwnerUserId==store.Actor?row.OpponentId:row.OwnerUserId;
        var account=await store.Db.Queryable<API.Domains.SystemManagement.Entities.User>().Where(x=>x.Id==other).FirstAsync();
        return new {row.Id,row.Version,status=row.Status=="pending"&&row.ExpiresAt<=DateTime.UtcNow?"expired":row.Status,
            opponentName=account?.DisplayName??"",opponentId=other,myColor=row.OwnerUserId==store.Actor?1:2,incoming=row.OpponentId==store.Actor,
            cells=System.Text.Json.JsonSerializer.Deserialize<int[]>(row.Cells),row.Moves,row.Winner,row.LastIndex,row.StartedAt,row.EndedAt,row.ExpiresAt};
    }
    public async Task<object> List(int page,int size)
    {
        AccountFeatureRepository.Page(page,size);var query=Accessible();
        var rows=AccountFeatureRepository.Utc(await query.OrderBy(x=>x.CreatedAt,OrderByType.Desc).OrderBy(x=>x.Id,OrderByType.Desc).ToPageListAsync(page,size));
        var items=new List<object>();foreach(var row in rows)items.Add(await View(row));
        return new {items,total=await query.CountAsync()};
    }
    public async Task Record(GomokuMatch row)
    {
        var ended=row.EndedAt!.Value;var started=row.StartedAt!.Value;var duration=(int)Math.Clamp((ended-started).TotalSeconds,0,int.MaxValue);
        foreach(var owner in new[]{row.OwnerUserId,row.OpponentId})
        {
            // 每位参与者有独立个人存档；双方记录在同一事务中生成。
            var session=new GameSession{OwnerUserId=owner,Game="gomoku",StartedAt=started,EndedAt=ended,Moves=row.Moves,DurationSeconds=duration,
                Board=System.Text.Json.JsonSerializer.Serialize(new{game="gomoku",rulesVersion=1,cells=System.Text.Json.JsonSerializer.Deserialize<int[]>(row.Cells),matchId=row.Id.ToString(),myColor=owner==row.OwnerUserId?1:2,online=true})};
            await store.Insert(session);
            await store.Insert(new GameRecord{OwnerUserId=owner,SessionId=session.Id,Game="gomoku",RulesVersion=1,StartedAt=started,EndedAt=ended,Moves=row.Moves,DurationSeconds=duration,Result=row.Winner==1?"black":row.Winner==2?"white":"draw",ClientReported=false});
        }
    }
}
