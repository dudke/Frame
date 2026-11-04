using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Games.Entities;
/// <summary>已结束的游戏成绩记录</summary>
[SugarTable("personal_game_record")]
[SugarIndex("ux_game_record_session", nameof(SessionId), OrderByType.Asc, true)]
[SugarIndex("ix_game_record_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(Game), OrderByType.Asc, nameof(EndedAt), OrderByType.Desc)]
[SugarIndex("ix_game_record_recent", nameof(OwnerUserId), OrderByType.Asc, nameof(EndedAt), OrderByType.Desc)]
public sealed class GameRecord : AccountFeatureEntity
{
    /// <summary>会话标识。</summary>
    public long SessionId { get; set; }
    /// <summary>游戏编码。</summary>
    [SugarColumn(Length = 30)] public string Game { get; set; } = "";
    /// <summary>规则版本号。</summary>
    public int RulesVersion { get; set; }
    /// <summary>游戏结果。</summary>
    [SugarColumn(Length = 30)] public string Result { get; set; } = "";
    /// <summary>得分。</summary>
    public int Score { get; set; }
    /// <summary>已走步数。</summary>
    public int Moves { get; set; }
    /// <summary>游戏耗时秒数。</summary>
    public int DurationSeconds { get; set; }
    /// <summary>开始时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime StartedAt { get; set; }
    /// <summary>结束时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime EndedAt { get; set; }
    // 第一版仅个人娱乐 不用于竞技排名
    /// <summary>是否为客户端上报成绩。</summary>
    public bool ClientReported { get; set; } = true;
}
