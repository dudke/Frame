using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Games.Entities;
/// <summary>游戏进行中的状态记录</summary>
[SugarTable("personal_game_session")]
[SugarIndex("ix_game_session_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(Game), OrderByType.Asc)]
public sealed class GameSession : AccountFeatureEntity
{
    /// <summary>游戏编码。</summary>
    [SugarColumn(Length = 30)] public string Game { get; set; } = "";
    /// <summary>规则版本号。</summary>
    public int RulesVersion { get; set; } = 1;
    /// <summary>棋盘状态 JSON。</summary>
    [SugarColumn(ColumnDataType = "text")] public string Board { get; set; } = "";
    /// <summary>得分。</summary>
    public int Score { get; set; }
    /// <summary>已走步数。</summary>
    public int Moves { get; set; }
    /// <summary>游戏耗时秒数。</summary>
    public int DurationSeconds { get; set; }
    /// <summary>开始时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    /// <summary>结束时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? EndedAt { get; set; }
}
