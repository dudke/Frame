using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Games.Entities;
[SugarTable("personal_game_record")]
[SugarIndex("ux_game_record_session", nameof(SessionId), OrderByType.Asc, true)]
[SugarIndex("ix_game_record_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(Game), OrderByType.Asc, nameof(EndedAt), OrderByType.Desc)]
[SugarIndex("ix_game_record_recent", nameof(OwnerUserId), OrderByType.Asc, nameof(EndedAt), OrderByType.Desc)]
public sealed class GameRecord : AccountFeatureEntity
{
    public long SessionId { get; set; }
    [SugarColumn(Length = 30)] public string Game { get; set; } = "";
    public int RulesVersion { get; set; }
    [SugarColumn(Length = 30)] public string Result { get; set; } = "";
    public int Score { get; set; }
    public int Moves { get; set; }
    public int DurationSeconds { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime StartedAt { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime EndedAt { get; set; }
    // 第一版仅个人娱乐，不用于竞技排名。
    public bool ClientReported { get; set; } = true;
}
