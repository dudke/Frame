using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Configuration.Entities;
/// <summary>
/// 主库平台注册设置 部署配置提供初始值 平台管理员可维护非敏感开关
/// </summary>
[SugarTable("sys_registration_policy")]
public sealed class RegistrationPolicy : BaseEntity
{
    [SugarColumn(DefaultValue = "300")] public int EmailCodeLifetimeSeconds { get; set; } = 300;
    [SugarColumn(DefaultValue = "60")] public int EmailResendSeconds { get; set; } = 60;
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
