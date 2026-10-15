// 登录认证与身份 业务规则
using API.Dtos;
using API.Entities;
using API.Repositories;
using API.Tools.Common;
using Mapster;
using System.Security.Claims;
namespace API.Services;
/// <summary>
/// 当前身份与菜单授权 管理员直接放行 普通账号按菜单按钮编码授权
/// </summary>
/// <param name="http">当前请求</param>
/// <param name="identity">身份仓储</param>
/// <param name="authorization">组织库菜单授权</param>
/// <param name="organization">已验证组织边界</param>
/// <param name="options">框架配置</param>
public sealed class CurrentUser(IHttpContextAccessor http, IdentityRepository identity, AuthorizationRepository authorization, OrganizationContext organization, FrameworkOptions options, OrganizationAccessService access)
{
    private HashSet<string>? permissions;
    /// <summary>
    /// 框架公共限制
    /// </summary>
    public FrameworkOptions Options => options;
    /// <summary>
    /// 当前登录组织
    /// </summary>
    public long OrganizationId => organization.RequiredId;
    /// <summary>
    /// 当前账号是否为管理员
    /// </summary>
    public bool IsAdministrator => organization.IsAdministrator;
    /// <summary>
    /// 当前账号标识
    /// </summary>
    public long Id => ActorId(http.HttpContext) ?? throw new BusinessException("请先登录", HttpStatusCode.Unauthorized);
    /// <summary>
    /// 读取验证成功的审计身份
    /// </summary>
    /// <param name="context">请求上下文</param>
    /// <returns>账号标识</returns>
    public static long? ActorId(HttpContext? context)
        => context?.Items["AuditUserId"] is long id ? id : context?.User.Identity?.IsAuthenticated == true
            && long.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var value) ? value : null;
    /// <summary>
    /// 读取账号信息
    /// </summary>
    /// <returns>有效账号</returns>
    public async Task<User> UserAsync() => await identity.AccountAsync(Id) ?? throw new BusinessException("账号不可用", HttpStatusCode.Unauthorized);
    /// <summary>
    /// 读取本次登录可用角色
    /// </summary>
    /// <returns>角色集合</returns>
    public Task<List<Role>> RolesAsync() => authorization.RolesAsync(Id);
    /// <summary>
    /// 当前请求目标组织的成员关系
    /// </summary>
    /// <returns>启用的成员关系</returns>
    public Task<OrganizationMember?> MemberAsync() => identity.MemberAsync(Id, OrganizationId);
    /// <summary>
    /// 判断按钮权限 管理员不依赖角色名称或账号名称
    /// </summary>
    /// <param name="code">权限编码</param>
    /// <returns>是否有权操作</returns>
    public async Task<bool> CanAsync(string code)
    {
        if (IsAdministrator) return true;
        if (code.StartsWith("organizations:", StringComparison.Ordinal)) return false;
        permissions ??= (await authorization.MenusAsync((await RolesAsync()).Select(x => x.Id).ToArray()))
            .Where(x => x.PermissionCode.Length > 0).Select(x => x.PermissionCode).ToHashSet(StringComparer.Ordinal);
        return permissions.Contains(code);
    }
    /// <summary>
    /// 检查业务动作授权
    /// </summary>
    /// <param name="code">权限编码</param>
    /// <returns>检查任务</returns>
    public async Task RequireAsync(string code)
    {
        if (!await CanAsync(code)) throw new BusinessException("没有该操作的权限", HttpStatusCode.Forbidden);
    }
    /// <summary>
    /// 读取前端身份 菜单及按钮权限
    /// </summary>
    /// <returns>登录状态</returns>
    public async Task<ProfileDto> ProfileAsync()
    {
        var roles = await RolesAsync();
        var menus = await authorization.MenusAsync(roles.Select(x => x.Id).ToArray());
        return new((await UserAsync()).Adapt<UserDto>(), roles.Select(x => x.Code).ToArray(),
            menus.Where(x => x.PermissionCode.Length > 0 && (IsAdministrator || !x.PermissionCode.StartsWith("organizations:", StringComparison.Ordinal))).Select(x => x.PermissionCode).Distinct().ToArray(),
            menus.Adapt<MenuDto[]>(), OrganizationId, IsAdministrator) { ManagementResources = await access.ManagementResourcesAsync() };
    }
}
