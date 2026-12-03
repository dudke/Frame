using System.ComponentModel.DataAnnotations;
namespace API.Domains.Games.Dtos;
/// <summary>五子棋对局邀请请求</summary>
/// <param name="TargetUserId">目标用户标识。</param>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
public sealed record GomokuInviteInput(long TargetUserId, [Required] string ClientRequestId,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Setup = false);
/// <summary>五子棋对局操作请求</summary>
/// <param name="Version">并发版本号。</param>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
public sealed record GomokuActionInput(int Version, [Required] string ClientRequestId);
/// <summary>五子棋邀请答复请求</summary>
/// <param name="Accept">是否接受申请。</param>
/// <param name="Version">并发版本号。</param>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
public sealed record GomokuRespondInput(bool Accept, int Version, [Required] string ClientRequestId);
/// <summary>五子棋落子请求</summary>
/// <param name="Index">棋盘位置索引。</param>
/// <param name="Version">并发版本号。</param>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
public sealed record GomokuMoveInput(int Index, int Version, [Required] string ClientRequestId);

/// <summary>双方协商开局；先手选择 1 表示邀请方，2 表示受邀方。</summary>
public sealed record GomokuSetupInput(int Version, [Required] string ClientRequestId, string? Mode = null, int? First = null, int? ThinkSeconds = null, int? Round = null);
/// <summary>扩展状态保存在既有棋盘 JSON 中，旧数组与无协商信息的棋谱保持兼容。</summary>
public sealed class GomokuRoomState
{
    public bool Setup { get; set; }
    public int Round { get; set; }
    public int OwnerColor { get; set; } = 1;
    public int ThinkSeconds { get; set; } = 60;
    public DateTime? ChoiceDeadline { get; set; }
    public DateTime? TurnDeadline { get; set; }
    public int? PauseRequestedBy { get; set; }
    public DateTime? PausedAt { get; set; }
    public double PausedSeconds { get; set; }
    public int? OwnerFirst { get; set; }
    public int? OpponentFirst { get; set; }
    public bool OwnerConfirmed { get; set; }
    public bool OpponentConfirmed { get; set; }
    public string Message { get; set; } = "";
    public double ElapsedSeconds(DateTime started, DateTime end) =>
        ((PausedAt ?? end) - started).TotalSeconds - PausedSeconds;
    public static GomokuRoomState Read(string json)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        return doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object && doc.RootElement.TryGetProperty("room", out var room)
            ? System.Text.Json.JsonSerializer.Deserialize<GomokuRoomState>(room.GetRawText()) ?? new() : new();
    }
    public string Pack(int[] cells, List<GomokuStep>? steps) => System.Text.Json.JsonSerializer.Serialize(new { cells, steps, room = this });
}
