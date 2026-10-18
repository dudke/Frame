using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Entities;
namespace API.Authentication.Dtos;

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
    /// <summary>同次身份加载取得的可选组织及对应权限</summary>
    public List<API.Domains.OrganizationManagement.Services.ManagedOrganizationDto> Organizations { get; init; } = [];
}
