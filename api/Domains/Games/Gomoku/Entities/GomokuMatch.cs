using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Games.Entities;
/// <summary>在线五子棋对局记录</summary>
[SugarTable("personal_gomoku_match")]
[SugarIndex("ix_gomoku_owner", nameof(OwnerUserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
[SugarIndex("ix_gomoku_opponent", nameof(OpponentId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class GomokuMatch : AccountFeatureEntity
{
    /// <summary>对手用户标识。</summary>
    public long OpponentId { get; set; }
    /// <summary>业务状态。</summary>
    [SugarColumn(Length=20)] public string Status { get; set; } = "pending";
    /// <summary>棋盘格子状态。</summary>
    [SugarColumn(ColumnDataType="text")] public string Cells { get; set; } = System.Text.Json.JsonSerializer.Serialize(new int[225]);
    /// <summary>已走步数。</summary>
    public int Moves { get; set; }
    /// <summary>获胜棋子编号。</summary>
    public int Winner { get; set; }
    /// <summary>最后落子位置。</summary>
    public int LastIndex { get; set; } = -1;
    /// <summary>过期时间。</summary>
    [SugarColumn(ColumnDataType="timestamp with time zone")] public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddMinutes(10);
    /// <summary>开始时间。</summary>
    [SugarColumn(ColumnDataType="timestamp with time zone",IsNullable=true)] public DateTime? StartedAt { get; set; }
    /// <summary>结束时间。</summary>
    [SugarColumn(ColumnDataType="timestamp with time zone",IsNullable=true)] public DateTime? EndedAt { get; set; }
}
