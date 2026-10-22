// 页面路由 /configuration/system-config
using API.Common.Entities;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Configuration.Entities;
/// <summary>
/// 主库账号安全策略 所有组织共享账号密码与锁定规则
/// </summary>
[SharedConfiguration, SugarTable("sys_security_policy")]
[SugarIndex("ux_sys_security_policy_code", nameof(Code), OrderByType.Asc, true)]
public sealed class SecurityPolicy : BaseEntity
{
    /// <summary>
    /// 平台策略编码
    /// </summary>
    [SugarColumn(Length = 100)] public string Code { get; set; } = "platform";
    /// <summary>
    /// 密码最小长度
    /// </summary>
    public int PasswordMinLength { get; set; }
    /// <summary>
    /// 密码最大长度
    /// </summary>
    public int PasswordMaxLength { get; set; }
    /// <summary>
    /// 连续失败锁定次数
    /// </summary>
    public int LockoutAttempts { get; set; }
    /// <summary>
    /// 锁定分钟数
    /// </summary>
    public int LockoutMinutes { get; set; }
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
