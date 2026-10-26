using static API.Domains.Personal.Repositories.AccountFeatureRepository;
using API.Domains.Personal.Repositories;
using API.Domains.Games.Entities;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Games.Repositories;
public sealed class GamesRepository(AccountFeatureRepository store, FrameworkOptions options)
{
    public AccountFeatureRepository Store => store;
    public static readonly FieldDefinition[] RecordFields = [new("game","游戏","text",true,false),new("result","结果","text",true,false),new("score","分数","number",true,false),new("moves","步数","number",true,false),new("durationSeconds","用时（秒）","number",true,false),new("startedAt","开始时间","date",true,false),new("endedAt","结束时间","date",true,false)];
    public async Task<GameSession> Active(string game) => Utc(await store.Own<GameSession>().Where(x => x.Game == game && x.RulesVersion == 1 && x.EndedAt == null).FirstAsync())!;
    public async Task<object> Records(int page, int size, string? game, string? result, string? filters = null)
    {
        AccountFeatureRepository.Page(page, size);
        if (!string.IsNullOrEmpty(game) && game is not ("twenty-forty-eight" or "gomoku")) throw new BusinessException("游戏类型无效");
        if (!string.IsNullOrEmpty(result) && result is not ("won" or "lost" or "black" or "white" or "draw" or "abandoned")) throw new BusinessException("查询参数无效");
        var query = store.Own<GameRecord>().WhereIF(!string.IsNullOrEmpty(game), x => x.Game == game).WhereIF(!string.IsNullOrEmpty(result), x => x.Result == result);
        var predicate=FieldCatalog.Predicate<GameRecord>(filters,options,definitions:RecordFields);
        if(predicate != null) query=query.Where(predicate);
        return new { items = Utc(await query.OrderBy(x => x.EndedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc).ToPageListAsync(page, size)), total = await query.CountAsync() };
    }
    public async Task<object> Lobby()
    {
        var recent = Utc(await store.Own<GameRecord>().OrderBy(x => x.EndedAt, OrderByType.Desc).Take(10).ToListAsync());
        var best = await store.Own<GameRecord>().Where(x => x.Game == "twenty-forty-eight" && x.Result != "abandoned").OrderBy(x => x.Score, OrderByType.Desc).FirstAsync();
        var wins = await store.Own<GameRecord>().Where(x => x.Game == "gomoku" && (x.Result == "black" || x.Result == "white")).CountAsync();
        var gomoku = await store.Own<GameRecord>().Where(x => x.Game == "gomoku" && (x.Result == "black" || x.Result == "white")).OrderBy(x => x.Moves).FirstAsync();
        return new { recent, best2048 = best?.Score ?? 0, gomokuFinished = wins, bestGomokuMoves = gomoku?.Moves };
    }
}
