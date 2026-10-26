using API.Authentication.Services;
using API.Domains.Personal.Repositories;
using API.Domains.Games.Repositories;
using API.Domains.Games.Entities;
using API.Domains.Games.Dtos;
using API.Tools.Common;
using System.Text.Json;
namespace API.Domains.Games.Services;
public sealed class GamesService(GamesRepository repository, CurrentUser current)
{
    private AccountFeatureRepository Store => repository.Store;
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
            }
        }
        catch (Exception error) when (error is JsonException or FormatException or InvalidOperationException or KeyNotFoundException or OverflowException)
        { throw new BusinessException("游戏存档无效"); }
    }
    public Task<object> Lobby() => repository.Lobby();
    public Task<object> Records(int page, int size, string? game, string? result, string? filters = null) => repository.Records(page, size, game, result, filters);
    public async Task<object?> Active(string game) { Kind(game); await current.RequireAsync("games-" + game + ":play"); return await repository.Active(game); }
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
                await Store.Insert(new GameRecord { OwnerUserId = Store.Actor, SessionId = row.Id, Game = row.Game, RulesVersion = row.RulesVersion,
                    StartedAt = row.StartedAt, EndedAt = row.EndedAt.Value, Result = input.Result!, Score = row.Score, Moves = row.Moves, DurationSeconds = row.DurationSeconds });
            }
            await Store.Save(row); return id;
        }));
        return await Store.Get<GameSession>(id);
    }
    public Task<long> Delete(long id, GameDeleteInput input) => Store.Transaction("game-owner:" + Store.Actor, async () => await Store.Command(input.ClientRequestId, "games-records:delete:" + id, input, async () =>
    {
        var row = await Store.Get<GameRecord>(id); AccountFeatureRepository.Check(row, input.Version); row.IsDeleted = true; await Store.Save(row); return id;
    }));
}
