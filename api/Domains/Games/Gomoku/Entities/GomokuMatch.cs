using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Games.Entities;
[SugarTable("personal_gomoku_match")]
[SugarIndex("ix_gomoku_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
[SugarIndex("ix_gomoku_opponent", nameof(OpponentId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class GomokuMatch : AccountFeatureEntity
{
    public long OpponentId { get; set; }
    [SugarColumn(Length=20)] public string Status { get; set; } = "pending";
    [SugarColumn(ColumnDataType="text")] public string Cells { get; set; } = System.Text.Json.JsonSerializer.Serialize(new int[225]);
    public int Moves { get; set; }
    public int Winner { get; set; }
    public int LastIndex { get; set; } = -1;
    [SugarColumn(ColumnDataType="timestamp with time zone")] public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddMinutes(10);
    [SugarColumn(ColumnDataType="timestamp with time zone",IsNullable=true)] public DateTime? StartedAt { get; set; }
    [SugarColumn(ColumnDataType="timestamp with time zone",IsNullable=true)] public DateTime? EndedAt { get; set; }
}
