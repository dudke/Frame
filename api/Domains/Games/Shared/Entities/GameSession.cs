using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Games.Entities;
[SugarTable("personal_game_session")]
[SugarIndex("ix_game_session_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(Game), OrderByType.Asc)]
public sealed class GameSession : AccountFeatureEntity
{
    [SugarColumn(Length = 30)] public string Game { get; set; } = "";
    public int RulesVersion { get; set; } = 1;
    [SugarColumn(ColumnDataType = "text")] public string Board { get; set; } = "";
    public int Score { get; set; }
    public int Moves { get; set; }
    public int DurationSeconds { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? EndedAt { get; set; }
}
