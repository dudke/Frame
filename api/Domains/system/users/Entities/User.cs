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
