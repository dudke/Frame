// 页面路由 /system/users
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.SystemManagement.Entities;

/// <summary>
/// 系统用户
/// </summary>
[SugarTable("sys_user", TableDescription = "系统用户")]
[SugarIndex("ux_sys_user_code", nameof(NormalizedUserName), OrderByType.Asc, true)]
public sealed class User : BaseEntity
{
    /// <summary>小程序功能模块偏好，仅供本人读取。</summary>
    [SugarColumn(ColumnDescription = "小程序模块偏好", ColumnDataType = "text", IsNullable = true)]
    public string? MiniProgramPreferences { get; set; }
    /// <summary>
    /// 小程序是否允许在本人有效组织之间切换
    /// </summary>
    [SugarColumn(ColumnDescription = "App自由选择组织", DefaultValue = "false")] public bool AllowAppOrganizationSelection { get; set; }
    /// <summary>
    /// 手机号已通过短信或微信服务端验证
    /// </summary>
    [SugarColumn(ColumnDescription = "手机号已验证", DefaultValue = "false")] public bool PhoneVerified { get; set; }
    /// <summary>
    /// 微信注册账号需要首次设置网页账号密码
    /// </summary>
    [SugarColumn(ColumnDescription = "需要设置账号密码", DefaultValue = "false")] public bool RequiresCredentials { get; set; }

    /// <summary>
    /// 是否管理员 仅管理员可设置
    /// </summary>
    [SugarColumn(ColumnDescription = "是否管理员")]
    public bool IsAdministrator { get; set; }
    /// <summary>
    /// 是否允许同端多处登录 默认每个客户端类型保留一个会话 不影响其他端
    /// </summary>
    [SugarColumn(ColumnDescription = "允许同端多处登录", DefaultValue = "false")]
    public bool AllowMultipleSessions { get; set; }

    /// <summary>
    /// 登录账号
    /// </summary>
    [SugarColumn(ColumnDescription = "登录账号", Length = 100)]
    public string UserName { get; set; } = "";
    /// <summary>
    /// 规范登录账号
    /// </summary>
    [SugarColumn(ColumnDescription = "规范登录账号", Length = 100)]
    public string NormalizedUserName { get; set; } = "";
    /// <summary>
    /// 显示名称
    /// </summary>
    [SugarColumn(ColumnDescription = "显示名称", Length = 100)]
    public string DisplayName { get; set; } = "";
    /// <summary>
    /// 手机号
    /// </summary>
    [SugarColumn(ColumnDescription = "手机号", Length = 32, DefaultValue = "''")]
    public string Phone { get; set; } = "";
    /// <summary>
    /// 邮箱
    /// </summary>
    [SugarColumn(ColumnDescription = "邮箱", Length = 254, DefaultValue = "''")]
    public string Email { get; set; } = "";
    /// <summary>
    /// 性别
    /// </summary>
    [SugarColumn(ColumnDescription = "性别", Length = 10, DefaultValue = "''")]
    public string Gender { get; set; } = "";
    /// <summary>
    /// 头像图片数据 仅通过本人资料接口读取
    /// </summary>
    [SugarColumn(ColumnDescription = "头像", ColumnDataType = "text", IsNullable = true)]
    public string? AvatarData { get; set; }
    /// <summary>
    /// 密码摘要
    /// </summary>
    [SugarColumn(ColumnDescription = "密码摘要", ColumnDataType = "text")]
    public string PasswordHash { get; set; } = "";
    /// <summary>
    /// 安全标识
    /// </summary>
    [SugarColumn(ColumnDescription = "安全标识", Length = 100)]
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")]
    public bool Enabled { get; set; } = true;
    /// <summary>
    /// 登录失败次数
    /// </summary>
    [SugarColumn(ColumnDescription = "登录失败次数")]
    public int AccessFailedCount { get; set; }
    /// <summary>
    /// 登录锁定截止时间
    /// </summary>
    [SugarColumn(ColumnDescription = "登录锁定截止时间", IsNullable = true, ColumnDataType = "timestamp with time zone")]
    public DateTime? LockoutEnd { get; set; }
}
