using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Configuration.Entities;
/// <summary>
/// 主库平台注册设置 部署配置提供初始值 平台管理员可维护非敏感开关
/// </summary>
[SugarTable("sys_registration_policy")]
public sealed class RegistrationPolicy : BaseEntity
{
    /// <summary>邮箱验证码有效期秒数。</summary>
    [SugarColumn(DefaultValue = "300")] public int EmailCodeLifetimeSeconds { get; set; } = 300;
    /// <summary>邮箱验证码重发间隔秒数。</summary>
    [SugarColumn(DefaultValue = "60")] public int EmailResendSeconds { get; set; } = 60;
    /// <summary>邮箱验证码最大验证次数。</summary>
    [SugarColumn(DefaultValue = "5")] public int EmailMaxAttempts { get; set; } = 5;
    /// <summary>
    /// 唯一平台配置键
    /// </summary>
    [SugarColumn(Length = 30)] public string Code { get; set; } = "platform";
    /// <summary>
    /// 演示组织用户注册开关
    /// </summary>
    public bool DemoRegistrationEnabled { get; set; } = true;
    /// <summary>
    /// 组织申请开关
    /// </summary>
    public bool OrganizationApplicationsEnabled { get; set; } = true;
    /// <summary>
    /// 微信手机号注册开关
    /// </summary>
    public bool MiniProgramRegistrationEnabled { get; set; } = true;
    /// <summary>
    /// 审核通知中的网站地址
    /// </summary>
    [SugarColumn(Length = 500)] public string PublicWebUrl { get; set; } = "";
}
