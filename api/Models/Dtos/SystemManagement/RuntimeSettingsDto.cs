using System.ComponentModel.DataAnnotations;
namespace API.Dtos;
/// <summary>
/// 语言资源写入参数 组织和审计字段由服务端维护
/// </summary>
public sealed class LanguageResourceInput
{
    /// <summary>
    /// 所属功能模块
    /// </summary>
    [Required, StringLength(100)] public string Module { get; set; } = "";
    /// <summary>
    /// 源界面文案
    /// </summary>
    [Required(AllowEmptyStrings = true), StringLength(4000)] public string Source { get; set; } = "";
    /// <summary>
    /// 翻译模板
    /// </summary>
    [Required, StringLength(4000)] public string Value { get; set; } = "";
    /// <summary>
    /// 是否启用覆盖
    /// </summary>
    public bool Enabled { get; set; } = true;
}
/// <summary>
/// 语言资源列表项 包含回退值与覆盖状态
/// </summary>
public sealed record LanguageResourceItem(string Code, string Module, string Culture, string Source,
    string Value, string DefaultValue, bool Overridden, bool Enabled);
/// <summary>
/// 白名单热更新参数与允许范围
/// </summary>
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
