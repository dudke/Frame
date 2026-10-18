using API.Domains.SystemManagement.Dtos;

namespace API.Authentication.Dtos;

/// <summary>
/// 账号密码登录入参
/// </summary>
public sealed class LoginDto
{
    /// <summary>
    /// 登录页预加载组织选项 与账号密码一起提交
    /// </summary>
    public long? OrganizationId { get; set; }

    /// <summary>
    /// 登录账号
    /// </summary>
    public string UserName { get; set; } = "";
    /// <summary>
    /// 登录密码
    /// </summary>
    public string Password { get; set; } = "";
}

/// <summary>
/// 登录页可选组织 仅包含公开标识与名称
/// </summary>
/// <param name="Id">组织标识</param>
/// <param name="Name">组织名称</param>
/// <param name="Code">组织编码</param>
public sealed record LoginOrganizationOption(long Id, string Name, string Code);

/// <summary>
/// 注册新账号并创建组织 不接受管理员标记或数据库连接
/// </summary>
public sealed class RegisterDto
{
    /// <summary>
    /// 组织名称
    /// </summary>
    public string OrganizationName { get; set; } = "";
    /// <summary>
    /// 组织编码 小写字母开头 后接小写字母数字或下划线
    /// </summary>
    public string OrganizationCode { get; set; } = "";
    /// <summary>
    /// 全局唯一登录账号
    /// </summary>
    public string UserName { get; set; } = "";
    /// <summary>
    /// 显示名称
    /// </summary>
    public string DisplayName { get; set; } = "";
    /// <summary>
    /// 登录密码
    /// </summary>
    public string Password { get; set; } = "";
}

/// <summary>
/// 刷新令牌入参
/// </summary>
public sealed class RefreshDto
{
    /// <summary>
    /// 登录或上次刷新返回的刷新令牌
    /// </summary>
    public string RefreshToken { get; set; } = "";
}

/// <summary>
/// 登录与刷新响应
/// </summary>
/// <param name="AccessToken">JWT 访问令牌</param>
/// <param name="RefreshToken">仅可使用一次的刷新令牌</param>
/// <param name="ExpiresAt">访问令牌到期时间</param>
/// <param name="User">用户公开信息</param>
public sealed record TokenDto(string AccessToken, string RefreshToken, DateTime ExpiresAt, UserDto User);

/// <summary>
/// 当前用户权限与导航信息
/// </summary>
/// <param name="User">用户公开信息</param>
/// <param name="Roles">角色编码集合</param>
/// <param name="Permissions">接口与按钮权限编码集合</param>
/// <param name="OrganizationId">登录时选定组织</param>
/// <param name="IsAdministrator">管理员标记</param>
/// <param name="Menus">有权访问的菜单平面集合 根据上级标识构建树</param>
public sealed record ProfileDto(UserDto User, string[] Roles, string[] Permissions, MenuDto[] Menus, long OrganizationId, bool IsAdministrator)
{
    /// <summary>
    /// 可在其他受管组织打开的管理页面 不作为当前组织动作权限
    /// </summary>
    public string[] ManagementResources { get; init; } = [];
    /// <summary>
    /// 同次身份加载取得的可选组织及对应权限
    /// </summary>
    public List<API.Domains.OrganizationManagement.Services.ManagedOrganizationDto> Organizations { get; init; } = [];
}

/// <summary>
/// 管理员重置密码与本人修改密码
/// </summary>
public sealed class PasswordDto
{
    /// <summary>
    /// 新密码
    /// </summary>
    public string Password { get; set; } = "";
    /// <summary>
    /// 本人修改密码时必须填写原密码
    /// </summary>
    public string? CurrentPassword { get; set; }
}
