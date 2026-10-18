using System.ComponentModel.DataAnnotations;
namespace API.Domains.Configuration.Dtos;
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
