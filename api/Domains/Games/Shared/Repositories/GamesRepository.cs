using static API.Domains.Personal.Repositories.AccountFeatureRepository;
using API.Domains.Personal.Repositories;
using API.Domains.Games.Entities;
using API.Domains.Games.Dtos;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Games.Repositories;
/// <summary>游戏数据访问</summary>
/// <param name="store">个人功能数据仓储。</param>
/// <param name="options">运行配置。</param>
/// <param name="reader">与便签共用的个人只读边界。</param>
/// <param name="current">当前账号权限。</param>
/// <param name="http">请求中的查看范围。</param>
public sealed class GamesRepository(AccountFeatureRepository store, FrameworkOptions options, API.Domains.Personal.Services.PersonalReadService reader, API.Authentication.Services.CurrentUser current, IHttpContextAccessor http)
{
    /// <summary>个人功能数据仓储。</summary>
    public AccountFeatureRepository Store => store;
    // 游戏记录沿用便签的查看他人按钮权限；空范围为本人，all 为全部启用账号。
    private async Task<ISugarQueryable<GameRecord>> ReadRecords()
    {
        if(http.HttpContext?.Request.Headers["X-Personal-User-Id"].ToString()=="all")
        {
            await current.RequireAsync("games-records:view-others");
            return store.Db.Queryable<GameRecord>().Where(x=>!x.IsDeleted && (x.OwnerUserId==store.Actor ||
                SqlFunc.Subqueryable<API.Domains.SystemManagement.Entities.User>().Where(u=>u.Id==x.OwnerUserId && u.Enabled && !u.IsDeleted).Any()));
        }
        await reader.SelectAsync("games-records");
        return store.Db.Queryable<GameRecord>().Where(x=>!x.IsDeleted && x.OwnerUserId==reader.UserId);
    }
    private async Task<GameRecordView[]> Views(List<GameRecord> rows)
    {
        var ids=rows.Select(x=>x.OwnerUserId).Distinct().ToArray();
        var names=ids.Length==0?new Dictionary<long,string>():(await store.Db.Queryable<API.Domains.SystemManagement.Entities.User>().Where(x=>ids.Contains(x.Id)).Select(x=>new{x.Id,x.DisplayName,x.UserName}).ToListAsync()).ToDictionary(x=>x.Id,x=>string.IsNullOrWhiteSpace(x.DisplayName)?x.UserName:x.DisplayName);
        return rows.Select(row=>GameRecordView.From(row,names.GetValueOrDefault(row.OwnerUserId,""))).ToArray();
    }
    /// <summary>游戏记录字段定义。</summary>
    public static readonly FieldDefinition[] RecordFields = [new("game","游戏","text",true,false),new("result","结果","text",true,false),new("score","分数","number",true,false),new("moves","步数","number",true,false),new("durationSeconds","用时（秒）","number",true,false),new("startedAt","开始时间","date",true,false),new("endedAt","结束时间","date",true,false)];
    /// <summary>游戏：读取尚未结束的游戏会话。</summary>
    /// <param name="game">游戏编码。</param>
    /// <returns>操作结果。</returns>
    public async Task<GameSession> Active(string game) => Utc(await store.Own<GameSession>().Where(x => x.Game == game && x.RulesVersion == 1 && x.EndedAt == null).FirstAsync())!;
    /// <summary>游戏：分页读取游戏成绩。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    /// <param name="game">游戏编码。</param>
    /// <param name="result">游戏结果。</param>
    /// <param name="filters">筛选条件。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> Records(int page, int size, string? game, string? result, string? filters = null, bool? online = null)
    {
        AccountFeatureRepository.Page(page, size);
        if (!string.IsNullOrEmpty(game) && game is not ("twenty-forty-eight" or "gomoku")) throw new BusinessException("游戏类型无效");
        if (!string.IsNullOrEmpty(result) && result is not ("won" or "lost" or "black" or "white" or "draw" or "abandoned")) throw new BusinessException("查询参数无效");
        var query = (await ReadRecords()).WhereIF(!string.IsNullOrEmpty(game), x => x.Game == game).WhereIF(!string.IsNullOrEmpty(result), x => x.Result == result);
        // 联机记录由服务端生成；既有单机记录均为客户端上报，无需扫描棋盘正文。
        if (online is bool isOnline)
        {
            var clientReported = !isOnline;
            query = query.Where(x => x.ClientReported == clientReported);
        }
        var predicate=FieldCatalog.Predicate<GameRecord>(filters,options,definitions:RecordFields);
        if(predicate != null) query=query.Where(predicate);
        return new { items = await Views(await query.OrderBy(x => x.EndedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc).ToPageListAsync(page, size)), total = await query.CountAsync() };
    }
    /// <summary>经记录和会话双重账号归属校验读取棋谱。</summary>
    public async Task<GameReplayView> Replay(long id)
    {
        var record=await (await ReadRecords()).Where(x=>x.Id==id).FirstAsync() ?? throw new BusinessException("记录不存在或无权访问",HttpStatusCode.NotFound);
        var session=await store.Db.Queryable<GameSession>().Where(x=>x.Id==record.SessionId && x.OwnerUserId==record.OwnerUserId && !x.IsDeleted).FirstAsync() ?? throw new BusinessException("记录不存在或无权访问",HttpStatusCode.NotFound);
        return new(session.Board,record.Result,UtcTime.FromDatabase(record.StartedAt),record.Game,record.Score,record.Moves,record.DurationSeconds,UtcTime.FromDatabase(record.EndedAt));
    }
    /// <summary>游戏：读取游戏大厅入口与统计。</summary>
    /// <returns>操作结果。</returns>
    public async Task<object> Lobby(bool includeRecent = true)
    {
        var recent = includeRecent ? await Views(await (await ReadRecords()).OrderBy(x => x.EndedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc).Take(10).ToListAsync()) : Array.Empty<GameRecordView>();
        // 聚合只返回统计值 不为最高分和最佳步数分别加载完整记录
        var stats = await (await ReadRecords()).Select(x => new
        {
            Best2048 = SqlFunc.IsNull(SqlFunc.AggregateMax(SqlFunc.IIF(x.Game == "twenty-forty-eight" && x.Result != "abandoned", x.Score, 0)), 0),
            GomokuFinished = SqlFunc.IsNull(SqlFunc.AggregateSum(SqlFunc.IIF(x.Game == "gomoku" && (x.Result == "black" || x.Result == "white"), 1, 0)), 0),
            BestGomokuMoves = SqlFunc.AggregateMin(SqlFunc.IIF(x.Game == "gomoku" && (x.Result == "black" || x.Result == "white"), (int?)x.Moves, null))
        }).FirstAsync();
        return new { recent, best2048 = stats?.Best2048 ?? 0, gomokuFinished = stats?.GomokuFinished ?? 0, bestGomokuMoves = stats?.BestGomokuMoves };
    }
}
