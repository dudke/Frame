// 页面路由 /login
using API.Authentication.Dtos;
using API.Authentication.Repositories;
using API.Common.Services;
using API.Common.Repositories;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.OrganizationManagement.Services;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using API.Domains.SystemManagement.Repositories;
// 登录认证与身份 业务规则
using API.Tools.Common;
using System.Security.Claims;
namespace API.Authentication.Services;
/// <summary>
/// 当前身份与菜单授权 管理员直接放行 普通账号按菜单按钮编码授权
/// </summary>
/// <param name="http">当前请求</param>
/// <param name="identity">身份仓储</param>
/// <param name="authorization">组织库菜单授权</param>
/// <param name="organization">已验证组织边界</param>
/// <param name="options">框架配置</param>
/// <param name="access">组织管理授权服务</param>
public sealed class CurrentUser(IHttpContextAccessor http, IdentityRepository identity, AuthorizationRepository authorization, OrganizationContext organization, FrameworkOptions options, OrganizationAccessService access, API.Domains.Personal.Repositories.PersonalAuthorizationRepository personalAuthorization)
{
    /// <summary>
    /// 当前请求解析出的权限编码 避免同一请求重复计算
    /// </summary>
    private HashSet<string>? permissions;
    /// <summary>
    /// 当前请求的用户读取任务 复用同次身份查询
    /// </summary>
    private Task<User>? user;
    /// <summary>
    /// 当前请求的角色读取任务 保持请求内一致
    /// </summary>
    private Task<List<Role>>? roles;
    /// <summary>
    /// 当前请求的菜单读取任务 不跨请求缓存授权
    /// </summary>
    private Task<List<Menu>>? menus;
    /// <summary>
    /// 当前请求的组织成员读取任务
    /// </summary>
    private Task<OrganizationMember?>? member;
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
    public Task<User> UserAsync() => user ??= ReadUserAsync();
    /// <summary>
    /// 请求内仅加载一次账号 不影响下一请求的停用或撤销校验
    /// </summary>
    /// <returns>有效账号</returns>
    private async Task<User> ReadUserAsync() => http.HttpContext?.Items["ValidatedAccount"] is User account && account.Id == Id
        ? BaseRepository<User>.NormalizeUtc(account)! : await identity.AccountAsync(Id) ?? throw new BusinessException("账号不可用", HttpStatusCode.Unauthorized);
    /// <summary>
    /// 读取本次登录可用角色
    /// </summary>
    /// <returns>角色集合</returns>
    public Task<List<Role>> RolesAsync() => roles ??= organization.Id == null ? Task.FromResult(new List<Role>()) : authorization.RolesAsync(Id);
    /// <summary>
    /// 同一请求复用有效菜单与按钮 不跨请求保存授权结果
    /// </summary>
    /// <returns>当前组织授权节点</returns>
    public Task<List<Menu>> MenusAsync() => menus ??= ReadMenusAsync();
    /// <summary>
    /// 使用本请求已加载角色读取菜单
    /// </summary>
    /// <returns>有效授权节点</returns>
    private async Task<List<Menu>> ReadMenusAsync()
    {
        var personal = await personalAuthorization.MenusAsync(Id, IsAdministrator);
        var definitions = API.Domains.Personal.Repositories.PersonalAuthorizationRepository.Definitions().Select(x => x.Code).ToHashSet();
        var organizational = organization.Id == null ? new List<Menu>() : await authorization.MenusAsync((await RolesAsync()).Select(x => x.Id).ToArray());
        return organizational.Where(x => !definitions.Contains(x.Code) && !API.Domains.Personal.Repositories.PersonalAuthorizationRepository.IsPersonalPermission(x.PermissionCode)).Concat(personal).ToList();
    }
    /// <summary>
    /// 当前请求目标组织的成员关系
    /// </summary>
    /// <returns>启用的成员关系</returns>
    public Task<OrganizationMember?> MemberAsync() => member ??= identity.MemberAsync(Id, OrganizationId);
    /// <summary>
    /// 判断按钮权限 管理员不依赖角色名称或账号名称
    /// </summary>
    /// <param name="code">权限编码</param>
    /// <returns>是否有权操作</returns>
    public async Task<bool> CanAsync(string code)
    {
        if (IsAdministrator) return true;
        if (code.StartsWith("organizations:", StringComparison.Ordinal)) return false;
        permissions ??= (await MenusAsync())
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
        var menus = await MenusAsync();
        var organizations = await access.OptionsAsync("global", menus.Select(x => x.PermissionCode).Where(x => x.Length > 0).Distinct().ToArray());
        var account = await UserAsync();
        return new(new ProfileUserDto(account.Id, account.UserName, account.DisplayName), roles.Select(x => x.Code).ToArray(),
            menus.Where(x => x.PermissionCode.Length > 0 && (IsAdministrator || !x.PermissionCode.StartsWith("organizations:", StringComparison.Ordinal))).Select(x => x.PermissionCode).Distinct().ToArray(),
            menus.Where(x => x.Kind is "menu" or "directory").Select(x => new NavigationMenuDto(x.Id, x.ParentId, x.Name, x.Code, x.Path, x.Sort)).ToArray(), organization.Id, IsAdministrator) { Organizations = organizations, AllowAppOrganizationSelection = account.AllowAppOrganizationSelection, RequiresCredentials = account.RequiresCredentials,
                ManagementResources = IsAdministrator ? OrganizationAccessService.Resources : OrganizationAccessService.Resources
                    .Where(resource => organizations.Any(org => org.Permissions.Contains(resource + ":read"))).ToArray() };
    }
}
