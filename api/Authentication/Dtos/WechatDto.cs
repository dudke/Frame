using System.ComponentModel.DataAnnotations;

namespace API.Authentication.Dtos;

/// <summary>
/// 微信临时凭据 不接受客户端 OpenId 或会话密钥
/// </summary>
public sealed class WechatDto
{
    /// <summary>
    /// wx.login 返回的一次性凭据
    /// </summary>
    [Required, StringLength(256)]
    public string Code { get; set; } = "";
    /// <summary>
    /// 进入的组织 后端仍验证成员资格
    /// </summary>
    [Range(1, long.MaxValue)]
    public long OrganizationId { get; set; }
}

/// <summary>
/// 手机号快捷登录 只接受微信一次性凭据 不接受客户端填写的手机号
/// </summary>
public sealed class WechatPhoneLoginDto
{
    /// <summary>
    /// 微信登录临时凭据
    /// </summary>
    [Required, StringLength(256)] public string Code { get; set; } = "";
    /// <summary>
    /// 用户点击手机号授权按钮后返回的临时凭据
    /// </summary>
    [Required, StringLength(256)] public string PhoneCode { get; set; } = "";
    /// <summary>
    /// 目标组织 后端仍验证成员资格
    /// </summary>
    [Range(1, long.MaxValue)] public long OrganizationId { get; set; }
}

/// <summary>
/// 本人确认手机号绑定 使用短期服务端证明或新授权凭据
/// </summary>
public sealed class WechatPhoneBindDto
{
    /// <summary>
    /// 首次手机号登录后返回的短期加密证明
    /// </summary>
    [StringLength(4096)] public string BindingProof { get; set; } = "";
    /// <summary>
    /// 已登录资料页主动授权时获取的微信登录凭据
    /// </summary>
    [StringLength(256)] public string Code { get; set; } = "";
    /// <summary>
    /// 已登录资料页主动授权的手机号凭据
    /// </summary>
    [StringLength(256)] public string PhoneCode { get; set; } = "";
}
