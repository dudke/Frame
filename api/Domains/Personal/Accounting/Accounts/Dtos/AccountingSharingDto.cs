namespace API.Domains.Personal.Dtos;
/// <summary>共享账本邀请请求</summary>
public sealed class AccountingInviteInput { /// <summary>用户账号。</summary>
public string UserName { get; set; } = ""; }
/// <summary>共享账本邀请答复</summary>
public sealed class AccountingInviteReply { /// <summary>是否接受申请。</summary>
public bool Accept { get; set; } }
