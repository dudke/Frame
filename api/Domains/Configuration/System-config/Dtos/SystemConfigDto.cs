// 页面路由 /configuration/system-config
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Configuration.Dtos;

/// <summary>
/// 白名单热更新参数与允许范围
/// </summary>
/// <param name="Code">配置编码</param>
/// <param name="Name">显示名称</param>
/// <param name="Value">当前配置值</param>
/// <param name="DefaultValue">默认配置值</param>
/// <param name="Minimum">允许的最小值</param>
/// <param name="Maximum">允许的最大值</param>
/// <param name="Unit">计量单位</param>
/// <param name="Description">配置说明</param>
/// <param name="Scope">配置作用域</param>
/// <param name="UsingDefaults">是否使用默认配置</param>
public sealed record RuntimeSettingItem(string Code, string Name, string Value, string DefaultValue,
    int Minimum, int Maximum, string Unit, string Description, string Scope, bool UsingDefaults = false);

/// <summary>
/// 平台账号策略写入参数
/// </summary>
public sealed class SecurityPolicyInput
{
    /// <summary>
    /// 密码最小长度
    /// </summary>
    [Range(6, 200)] public int PasswordMinLength { get; set; }
    /// <summary>
    /// 密码最大长度
    /// </summary>
    [Range(6, 200)] public int PasswordMaxLength { get; set; }
    /// <summary>
    /// 连续失败锁定次数
    /// </summary>
    [Range(1, 100)] public int LockoutAttempts { get; set; }
    /// <summary>
    /// 锁定分钟数
    /// </summary>
    [Range(1, 1440)] public int LockoutMinutes { get; set; }
    /// <summary>
    /// 必须包含数字
    /// </summary>
    public bool RequireDigit { get; set; }
    /// <summary>
    /// 必须包含大写字母
    /// </summary>
    public bool RequireUppercase { get; set; }
    /// <summary>
    /// 必须包含小写字母
    /// </summary>
    public bool RequireLowercase { get; set; }
    /// <summary>
    /// 必须包含特殊字符
    /// </summary>
    public bool RequireNonAlphanumeric { get; set; }
}

/// <summary>
/// 系统配置输入 允许空配置值
/// </summary>
/// <param name="Name">名称</param>
/// <param name="Value">待保存的值</param>
/// <param name="Remark">备注</param>
public sealed record ConfigInput([Required, StringLength(100)] string Name, [Required(AllowEmptyStrings = true), StringLength(16000)] string Value,
    [Required(AllowEmptyStrings = true), StringLength(1000)] string Remark = "");

/// <summary>
/// 平台注册开关和审核通知网站地址
/// </summary>
/// <param name="DemoRegistrationEnabled">演示组织公开注册</param>
/// <param name="OrganizationApplicationsEnabled">组织申请</param>
/// <param name="MiniProgramRegistrationEnabled">微信手机号注册</param>
/// <param name="PublicWebUrl">网站登录地址</param>
/// <param name="EmailCodeLifetimeSeconds">邮箱验证码有效期秒数。</param>
/// <param name="EmailResendSeconds">邮箱验证码重发间隔秒数。</param>
/// <param name="EmailMaxAttempts">邮箱验证码最大验证次数。</param>
public sealed record RegistrationPolicyInput(bool DemoRegistrationEnabled, bool OrganizationApplicationsEnabled, bool MiniProgramRegistrationEnabled, [Required, StringLength(500)] string PublicWebUrl, [Range(60,1800)] int EmailCodeLifetimeSeconds = 300, [Range(30,600)] int EmailResendSeconds = 60, [Range(1,10)] int EmailMaxAttempts = 5);
