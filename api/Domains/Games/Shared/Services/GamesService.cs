using API.Authentication.Services;
using API.Domains.Personal.Repositories;
using API.Domains.Games.Repositories;
using API.Domains.Games.Entities;
using API.Domains.Games.Dtos;
using API.Tools.Common;
using System.Text.Json;
namespace API.Domains.Games.Services;
/// <summary>游戏业务服务</summary>
/// <param name="repository">数据仓储。</param>
/// <param name="current">当前用户。</param>
public sealed class GamesService(GamesRepository repository, CurrentUser current)
{
    private AccountFeatureRepository Store => repository.Store;
    /// <summary>游戏：取得指定游戏的规则实现。</summary>
    /// <param name="game">游戏编码。</param>
    public static void Kind(string game) { if (game is not ("twenty-forty-eight" or "gomoku")) throw new BusinessException("游戏类型无效"); }
    private static void Board(string game, string board)
    {
        if (string.IsNullOrEmpty(board) || board.Length > 10000) throw new BusinessException("游戏存档无效");
        try
        {
            using var doc = JsonDocument.Parse(board);
            var root = doc.RootElement;
            if (root.GetProperty("rulesVersion").GetInt32() != 1 || root.GetProperty("game").GetString() != game) throw new FormatException();
            if (root.TryGetProperty("continued", out var continued) && continued.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw new FormatException();
            var cells = root.GetProperty("cells");
            if (cells.GetArrayLength() != (game == "gomoku" ? 225 : 16)) throw new FormatException();
            foreach (var cell in cells.EnumerateArray())
            {
                var value = cell.GetInt32();
                if (game == "gomoku" ? !GameRulesGomoku.ValidCell(value) : !GameRules2048.ValidCell(value)) throw new FormatException();
            }
            if (game == "gomoku")
            {
                var values = cells.EnumerateArray().Select(x => x.GetInt32()).ToArray();
                var black = values.Count(x => x == 1); var white = values.Count(x => x == 2);
                if (black != white && black != white + 1) throw new FormatException();
                if(root.TryGetProperty("steps",out var steps) && steps.ValueKind!=JsonValueKind.Null)
                {
                    if(steps.ValueKind!=JsonValueKind.Array || steps.GetArrayLength()!=black+white)throw new FormatException();
                    var replay=new int[225];var previous=0;var count=0;
                    foreach(var step in steps.EnumerateArray())
                    {
                        var index=step.GetProperty("index").GetInt32();var seconds=step.GetProperty("seconds").GetInt32();
                        if(index is <0 or >=225 || seconds<previous || seconds>31536000 || replay[index]!=0)throw new FormatException();
                        replay[index]=++count%2==1?1:2;previous=seconds;
                    }
                    if(!replay.SequenceEqual(values))throw new FormatException();
                }
            }
        }
        catch (Exception error) when (error is JsonException or FormatException or InvalidOperationException or KeyNotFoundException or OverflowException)
        { throw new BusinessException("游戏存档无效"); }
    }
    /// <summary>游戏：读取游戏大厅入口与统计。</summary>
    /// <returns>操作结果。</returns>
    public Task<object> Lobby(bool includeRecent = true) => repository.Lobby(includeRecent);
    /// <summary>游戏：分页读取游戏成绩。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    /// <param name="game">游戏编码。</param>
    /// <param name="result">游戏结果。</param>
    /// <param name="filters">筛选条件。</param>
    /// <returns>操作结果。</returns>
    public Task<object> Records(int page, int size, string? game, string? result, string? filters = null, bool? online = null) => repository.Records(page, size, game, result, filters, online);
    /// <summary>按账号权限读取棋谱详情。</summary>
    public async Task<GameReplayView> Replay(long id){await current.RequireAsync("games-records:read");return await repository.Replay(id);}
    /// <summary>游戏：读取尚未结束的游戏会话。</summary>
    /// <param name="game">游戏编码。</param>
    /// <returns>操作结果。</returns>
    public async Task<object?> Active(string game) { Kind(game); await current.RequireAsync("games-" + game + ":play"); return await repository.Active(game); }
    /// <summary>游戏：创建游戏会话。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public async Task<GameSession> Start(GameStartInput input)
    {
        Kind(input.Game); await current.RequireAsync("games-" + input.Game + ":play");
        if (input.RulesVersion != 1) throw new BusinessException("游戏规则版本无效"); Board(input.Game, input.Board);
        var id = await Store.Transaction("game-owner:" + Store.Actor, async () => await Store.Command(input.ClientRequestId, "games:start", input, async () =>
        {
            var active = await repository.Active(input.Game); if (active != null) return active.Id;
            var row = new GameSession { OwnerUserId = Store.Actor, Game = input.Game, Board = input.Board, RulesVersion = input.RulesVersion };
            await Store.Insert(row); return row.Id;
        }));
        return await Store.Get<GameSession>(id);
    }
    /// <summary>游戏：保存数据。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <param name="finish">是否结束游戏。</param>
    /// <returns>操作结果。</returns>
    public async Task<GameSession> Save(long id, GameSaveInput input, bool finish)
    {
        var existing = await Store.Get<GameSession>(id); Kind(existing.Game); await current.RequireAsync("games-" + existing.Game + ":play");
        if (input.Score < 0 || input.Moves is < 0 or > 1000000 || input.DurationSeconds is < 0 or > 31536000
            || finish && (existing.Game == "gomoku" ? input.Result is not ("black" or "white" or "draw" or "abandoned") : input.Result is not ("won" or "lost" or "abandoned"))
            || !finish && input.Result != null) throw new BusinessException("游戏成绩字段无效");
        Board(existing.Game, input.Board);
        await Store.Transaction("game-owner:" + Store.Actor, async () => await Store.Command(input.ClientRequestId, "games:" + (finish ? "finish:" : "save:") + id, input, async () =>
        {
            var row = await Store.Get<GameSession>(id);
            if (row.EndedAt != null) throw new BusinessException("对局已结束，请刷新记录", HttpStatusCode.Conflict);
            AccountFeatureRepository.Check(row, input.Version);
            if (input.Moves < row.Moves || input.DurationSeconds < row.DurationSeconds) throw new BusinessException("游戏进度不能倒退");
            row.Board = input.Board; row.Score = input.Score; row.Moves = input.Moves; row.DurationSeconds = input.DurationSeconds;
            if (finish)
            {
                row.EndedAt = DateTime.UtcNow;
                if (row.Game != "gomoku" || row.Moves > 0)
                {
                    await Store.Insert(new GameRecord { OwnerUserId = Store.Actor, SessionId = row.Id, Game = row.Game, RulesVersion = row.RulesVersion,
                        StartedAt = row.StartedAt, EndedAt = row.EndedAt.Value, Result = input.Result!, Score = row.Score, Moves = row.Moves, DurationSeconds = row.DurationSeconds });
                }
            }
            await Store.Save(row); return id;
        }));
        return await Store.Get<GameSession>(id);
    }
    /// <summary>游戏：删除记录。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public Task<long> Delete(long id, GameDeleteInput input) => Store.Transaction("game-owner:" + Store.Actor, async () => await Store.Command(input.ClientRequestId, "games-records:delete:" + id, input, async () =>
    {
        var row = await Store.Get<GameRecord>(id); AccountFeatureRepository.Check(row, input.Version); row.IsDeleted = true; await Store.Save(row); return id;
    }));
}
