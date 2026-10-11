// 接口契约 管理与认证入参出参
namespace API.Dtos;
#region 身份认证契约
/// <summary>
/// 账号密码登录入参
/// </summary>
public sealed class LoginDto
{
    /// <summary>
    /// 登录时选定的组织 首次校验账号密码后获取选项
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
public sealed record ProfileDto(UserDto User, string[] Roles, string[] Permissions, MenuDto[] Menus, long OrganizationId, bool IsAdministrator);
#endregion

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
