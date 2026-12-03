namespace API.Domains.Games.Dtos;
/// <summary>游戏记录摘要 包含展示所需的归属账号标识和名称，不返回内部审计列。</summary>
public sealed record GameRecordView(long Id, long SessionId, string Game, string Result, int Score, int Moves,
    int DurationSeconds, DateTime StartedAt, DateTime EndedAt, int Version, bool ClientReported, long OwnerUserId, string OwnerName)
{
    /// <summary>游戏成绩：将实体转换为展示数据。</summary>
    /// <param name="row">数据记录。</param>
    /// <param name="ownerName">批量读取的所属人名称。</param>
    /// <returns>操作结果。</returns>
    public static GameRecordView From(API.Domains.Games.Entities.GameRecord row, string ownerName = "") => new(row.Id, row.SessionId, row.Game,
        row.Result, row.Score, row.Moves, row.DurationSeconds, API.Tools.Common.UtcTime.FromDatabase(row.StartedAt),
        API.Tools.Common.UtcTime.FromDatabase(row.EndedAt), row.Version, row.ClientReported, row.OwnerUserId, ownerName);
}
/// <summary>开始游戏的请求</summary>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
/// <param name="Game">游戏编码。</param>
/// <param name="RulesVersion">规则版本号。</param>
/// <param name="Board">棋盘状态 JSON。</param>
public sealed record GameStartInput(string ClientRequestId, string Game, int RulesVersion, string Board);
/// <summary>保存游戏进度或成绩的请求</summary>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
/// <param name="Version">并发版本号。</param>
/// <param name="Board">棋盘状态 JSON。</param>
/// <param name="Score">得分。</param>
/// <param name="Moves">已走步数。</param>
/// <param name="DurationSeconds">游戏耗时秒数。</param>
/// <param name="Result">游戏结果。</param>
public sealed record GameSaveInput(string ClientRequestId, int Version, string Board, int Score, int Moves, int DurationSeconds, string? Result);
/// <summary>删除游戏成绩的请求</summary>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
/// <param name="Version">并发版本号。</param>
public sealed record GameDeleteInput(string ClientRequestId, int Version);

/// <summary>按落子顺序记录棋盘位置和从开局起的秒数。</summary>
public sealed record GomokuStep([property:System.Text.Json.Serialization.JsonPropertyName("index")] int Index, [property:System.Text.Json.Serialization.JsonPropertyName("seconds")] int Seconds);
/// <summary>棋谱详情只按需读取，不进入记录列表。</summary>
public sealed record GameReplayView(string Board, string Result, DateTime StartedAt, string Game, int Score, int Moves, int DurationSeconds, DateTime EndedAt);
