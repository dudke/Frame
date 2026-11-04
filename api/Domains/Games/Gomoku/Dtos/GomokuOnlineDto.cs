using System.ComponentModel.DataAnnotations;
namespace API.Domains.Games.Dtos;
/// <summary>五子棋对局邀请请求</summary>
/// <param name="TargetUserId">目标用户标识。</param>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
public sealed record GomokuInviteInput(long TargetUserId, [Required] string ClientRequestId);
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
