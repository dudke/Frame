using System.ComponentModel.DataAnnotations;
namespace API.Domains.Games.Dtos;
public sealed record GomokuInviteInput(long TargetUserId, [Required] string ClientRequestId);
public sealed record GomokuActionInput(int Version, [Required] string ClientRequestId);
public sealed record GomokuRespondInput(bool Accept, int Version, [Required] string ClientRequestId);
public sealed record GomokuMoveInput(int Index, int Version, [Required] string ClientRequestId);
