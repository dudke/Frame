using API.Common.Entities;
using SqlSugar;

namespace API.Authentication.Entities;

/// <summary>
/// 微信小程序身份与后台账号绑定 主库保存并保留解绑审计
/// </summary>
[SugarTable("auth_wechat_binding", TableDescription = "微信账号绑定")]
[SugarIndex("ux_auth_wechat_identity", nameof(IdentityHash), OrderByType.Asc, true)]
[SugarIndex("ix_auth_wechat_verified_phone", nameof(VerifiedPhoneHash), OrderByType.Asc)]
public sealed class WechatBinding : BaseEntity
{
    /// <summary>
    /// 小程序标识和 OpenId 的 SHA256 摘要
    /// </summary>
    [SugarColumn(Length = 64)]
    public string IdentityHash { get; set; } = "";
    /// <summary>
    /// 后台账号标识 不从客户端接收
    /// </summary>
    public long UserId { get; set; }
    /// <summary>
    /// 经微信验证并与账号确认过的手机号摘要 普通联系手机号不作为登录凭据
    /// </summary>
    [SugarColumn(Length = 64, DefaultValue = "''")]
    public string VerifiedPhoneHash { get; set; } = "";
    /// <summary>
    /// 手机号完成账号确认的 UTC 时间
    /// </summary>
    [SugarColumn(IsNullable = true, ColumnDataType = "timestamp with time zone")]
    public DateTime? PhoneVerifiedAt { get; set; }
}
