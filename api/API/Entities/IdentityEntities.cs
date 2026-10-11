// 数据库实体 公共字段及表字段描述
using SqlSugar;

namespace API.Entities;

#region 身份权限与组织实体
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
    /// 岗位标识
    /// </summary>
    [SugarColumn(ColumnDescription = "岗位标识", IsNullable = true)]
    public long? PositionId { get; set; }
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

/// <summary>
/// 系统角色
/// </summary>
[SugarTable("auth_role", TableDescription = "系统角色")]
[SugarIndex("ux_auth_role_code", nameof(OrganizationId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Role : BaseEntity
{
    /// <summary>
    /// 角色名称
    /// </summary>
    [SugarColumn(ColumnDescription = "角色名称", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>
    /// 角色编码
    /// </summary>
    [SugarColumn(ColumnDescription = "角色编码", Length = 100)]
    public string Code { get; set; } = "";
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")]
    public bool Enabled { get; set; } = true;
}



/// <summary>
/// 系统菜单
/// </summary>
[SugarTable("sys_menu", TableDescription = "系统菜单")]
[SugarIndex("ux_sys_menu_code", nameof(OrganizationId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Menu : BaseEntity
{
    /// <summary>
    /// 菜单名称
    /// </summary>
    [SugarColumn(ColumnDescription = "菜单名称", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>
    /// 菜单编码
    /// </summary>
    [SugarColumn(ColumnDescription = "菜单编码", Length = 100)]
    public string Code { get; set; } = "";
    /// <summary>
    /// 上级菜单标识
    /// </summary>
    [SugarColumn(ColumnDescription = "上级菜单标识", IsNullable = true)]
    public long? ParentId { get; set; }
    /// <summary>
    /// 前端路径
    /// </summary>
    [SugarColumn(ColumnDescription = "前端路径", Length = 300)]
    public string Path { get; set; } = "";
    /// <summary>
    /// 前端组件
    /// </summary>
    [SugarColumn(ColumnDescription = "前端组件", Length = 300)]
    public string Component { get; set; } = "";
    /// <summary>
    /// 关联权限编码
    /// </summary>
    [SugarColumn(ColumnDescription = "关联权限编码", Length = 100)]
    public string PermissionCode { get; set; } = "";
    /// <summary>
    /// 菜单类型 目录 菜单 按钮
    /// </summary>
    [SugarColumn(ColumnDescription = "菜单类型 目录 菜单 按钮", Length = 20)]
    public string Kind { get; set; } = "menu";
    /// <summary>
    /// 排序
    /// </summary>
    [SugarColumn(ColumnDescription = "排序")]
    public int Sort { get; set; }
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")]
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// 组织信息
/// </summary>
[SugarTable("org_organization", TableDescription = "组织信息")]
[SugarIndex("ux_org_organization_code", nameof(Code), OrderByType.Asc, true)]
public sealed class Organization : BaseEntity
{
    /// <summary>
    /// 组织数据库名 由服务器根据编码生成
    /// </summary>
    [SugarColumn(ColumnDescription = "组织数据库名", Length = 63)]
    public string DatabaseName { get; set; } = "";
    /// <summary>
    /// 数据库初始化完成
    /// </summary>
    [SugarColumn(ColumnDescription = "数据库初始化完成")]
    public bool IsReady { get; set; }

    /// <summary>
    /// 组织名称
    /// </summary>
    [SugarColumn(ColumnDescription = "组织名称", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>
    /// 组织编码
    /// </summary>
    [SugarColumn(ColumnDescription = "组织编码", Length = 100)]
    public string Code { get; set; } = "";
    /// <summary>
    /// 上级组织标识
    /// </summary>
    [SugarColumn(ColumnDescription = "上级组织标识", IsNullable = true)]
    public long? ParentId { get; set; }
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")]
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// 组织岗位
/// </summary>
[SugarTable("org_position", TableDescription = "组织岗位")]
[SugarIndex("ux_org_position_code", nameof(OrganizationId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Position : BaseEntity
{
    /// <summary>
    /// 岗位名称
    /// </summary>
    [SugarColumn(ColumnDescription = "岗位名称", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>
    /// 岗位编码
    /// </summary>
    [SugarColumn(ColumnDescription = "岗位编码", Length = 100)]
    public string Code { get; set; } = "";
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")]
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// 用户角色关联
/// </summary>
[SugarTable("auth_user_role", TableDescription = "用户角色关联")]
[SugarIndex("ix_auth_user_role_owner", nameof(UserId), OrderByType.Asc)]
public sealed class UserRole : BaseEntity
{
    /// <summary>
    /// 用户标识
    /// </summary>
    [SugarColumn(ColumnDescription = "用户标识")]
    public long UserId { get; set; }
    /// <summary>
    /// 角色标识
    /// </summary>
    [SugarColumn(ColumnDescription = "角色标识")]
    public long RoleId { get; set; }
}



/// <summary>
/// 角色菜单关联
/// </summary>
[SugarTable("auth_role_menu", TableDescription = "角色菜单关联")]
[SugarIndex("ix_auth_role_menu_owner", nameof(RoleId), OrderByType.Asc)]
public sealed class RoleMenu : BaseEntity
{
    /// <summary>
    /// 角色标识
    /// </summary>
    [SugarColumn(ColumnDescription = "角色标识")]
    public long RoleId { get; set; }
    /// <summary>
    /// 菜单标识
    /// </summary>
    [SugarColumn(ColumnDescription = "菜单标识")]
    public long MenuId { get; set; }
}



/// <summary>
/// 登录会话
/// </summary>
[SugarTable("auth_session", TableDescription = "登录会话")]
public sealed class AuthSession : BaseEntity
{
    /// <summary>
    /// 用户标识
    /// </summary>
    [SugarColumn(ColumnDescription = "用户标识")]
    public long UserId { get; set; }
    /// <summary>
    /// 会话到期时间
    /// </summary>
    [SugarColumn(ColumnDescription = "会话到期时间", ColumnDataType = "timestamp with time zone")]
    public DateTime ExpiresAt { get; set; }
}

/// <summary>
/// 刷新令牌
/// </summary>
[SugarTable("auth_refresh_token", TableDescription = "刷新令牌")]
[SugarIndex("ux_auth_refresh_token_hash", nameof(TokenHash), OrderByType.Asc, true)]
public sealed class RefreshToken : BaseEntity
{
    /// <summary>
    /// 登录会话标识
    /// </summary>
    [SugarColumn(ColumnDescription = "登录会话标识")]
    public long SessionId { get; set; }
    /// <summary>
    /// 令牌摘要
    /// </summary>
    [SugarColumn(ColumnDescription = "令牌摘要", Length = 64)]
    public string TokenHash { get; set; } = "";
    /// <summary>
    /// 令牌到期时间
    /// </summary>
    [SugarColumn(ColumnDescription = "令牌到期时间", ColumnDataType = "timestamp with time zone")]
    public DateTime ExpiresAt { get; set; }
    /// <summary>
    /// 令牌使用时间
    /// </summary>
    [SugarColumn(ColumnDescription = "令牌使用时间", IsNullable = true, ColumnDataType = "timestamp with time zone")]
    public DateTime? ConsumedAt { get; set; }
}

/// <summary>
/// 登录日志
/// </summary>
[SugarTable("log_login_log", TableDescription = "登录日志")]
public sealed class LoginLog : BaseEntity
{
    /// <summary>
    /// 用户标识
    /// </summary>
    [SugarColumn(ColumnDescription = "用户标识", IsNullable = true)]
    public long? UserId { get; set; }
    /// <summary>
    /// 登录账号
    /// </summary>
    [SugarColumn(ColumnDescription = "登录账号", Length = 100)]
    public string UserName { get; set; } = "";
    /// <summary>
    /// 客户端地址
    /// </summary>
    [SugarColumn(ColumnDescription = "客户端地址", Length = 100)]
    public string ClientIp { get; set; } = "";
    /// <summary>
    /// 成功标记
    /// </summary>
    [SugarColumn(ColumnDescription = "成功标记")]
    public bool IsSuccess { get; set; }
    /// <summary>
    /// 结果说明
    /// </summary>
    [SugarColumn(ColumnDescription = "结果说明", Length = 200)]
    public string Reason { get; set; } = "";
}

#endregion
