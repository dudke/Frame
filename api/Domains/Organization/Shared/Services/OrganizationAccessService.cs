// 页面路由 /organization/departments
// 页面路由 /organization/positions
// 页面路由 /system/users
using API.Authentication.Repositories;
using API.Authentication.Services;
using API.Common.Services;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;

namespace API.Domains.OrganizationManagement.Services;

/// <summary>
/// 请求级组织管理边界 目标角色权限来自目标组织库
/// </summary>
/// <param name="factory">数据库连接工厂</param>
/// <param name="identity">共享身份数据仓储</param>
/// <param name="context">当前组织上下文</param>
/// <param name="http">当前请求访问器</param>
public sealed class OrganizationAccessService(DatabaseFactory factory, IdentityRepository identity,
    OrganizationContext context, IHttpContextAccessor http)
{
    /// <summary>
    /// 允许选择管理组织的功能资源
    /// </summary>
    public static readonly string[] Resources = ["organization-applications", "service-files", "sessions", "login-logs", "operation-logs", "roles", "menus", "departments", "positions", "users", "mail", "redis", "rabbitmq", "scheduled-jobs", "job-logs", "audit-logs", "exception-logs", "files", "code-generator", "system-config", "dictionary", "language-resources"];
    /// <summary>
    /// 返回允许选择的组织及该组织动作权限
    /// </summary>
    /// <param name="resource">管理资源</param>
    /// <param name="loginPermissions">调用方本请求已读取的登录组织权限</param>
    /// <returns>组织选项</returns>
    public async Task<List<ManagedOrganizationDto>> OptionsAsync(string resource, string[]? loginPermissions = null)
    {
        if (resource != "global" && !Resources.Contains(resource)) throw new BusinessException("不支持此资源的组织筛选");
        var actor = CurrentUser.ActorId(http.HttpContext) ?? throw new BusinessException("请先登录", HttpStatusCode.Unauthorized);
        using var catalog = factory.Create(factory.CatalogName);
        // 在主库一次筛出可管理组织 不为每个不可见组织单独查询成员关系
        var rows = await catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.Enabled && x.IsReady)
            .WhereIF(!context.IsAdministrator, x => x.Id == context.LoginOrganizationId
                || SqlFunc.Subqueryable<OrganizationMember>().Where(m => !m.IsDeleted && m.Enabled
                    && m.UserId == actor && m.OrganizationId == x.Id).Any())
            .OrderBy(x => x.Name).ToListAsync();
        var result = new List<ManagedOrganizationDto>();
        foreach (var org in rows)
        {
            var permissions = context.IsAdministrator ? Array.Empty<string>() : org.Id == context.Id && loginPermissions is not null
                ? loginPermissions : await PermissionsAsync(actor, org);
            if (resource != "global" && !context.IsAdministrator && !permissions.Contains(resource + ":read")) continue;
            result.Add(new(org.Id, org.Name, permissions));
        }
        return result;
    }
    /// <summary>
    /// 读取目标组织有效角色的动作 不复用登录组织权限
    /// </summary>
    /// <param name="userId">账号</param>
    /// <param name="org">组织</param>
    /// <returns>权限编码</returns>
    private async Task<string[]> PermissionsAsync(long userId, Organization org)
    {
        using var db = factory.Create(org.DatabaseName);
        return (await db.Queryable<Menu>().InnerJoin<RoleMenu>((m, link) => m.Id == link.MenuId)
            .InnerJoin<Role>((m, link, role) => link.RoleId == role.Id)
            .InnerJoin<UserRole>((m, link, role, assigned) => role.Id == assigned.RoleId)
            .Where((m, link, role, assigned) => !m.IsDeleted && m.Enabled && m.OrganizationId == org.Id
                && !link.IsDeleted && link.OrganizationId == org.Id && !role.IsDeleted && role.Enabled && role.OrganizationId == org.Id
                && !assigned.IsDeleted && assigned.OrganizationId == org.Id && assigned.UserId == userId)
            .Select((m, link, role, assigned) => m.PermissionCode).Distinct().ToListAsync()).Where(x => !string.IsNullOrWhiteSpace(x)
                && !API.Domains.Personal.Repositories.PersonalAuthorizationRepository.IsPersonalPermission(x)).ToArray();
    }
    /// <summary>
    /// 认证之后授权之前选择请求目标
    /// </summary>
    /// <param name="request">当前请求</param>
    /// <returns>检查任务</returns>
    public async Task SelectAsync(HttpContext request)
    {
        var value = request.Request.Headers["X-Organization-Id"].ToString();
        if (value.Length == 0) return;
        if (request.User.Identity?.IsAuthenticated != true) throw new BusinessException("请先登录", HttpStatusCode.Unauthorized);
        var segments = request.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var resource = segments.Length > 1 && segments[0] == "api" ? segments[1] : "";
        // 个人和共享请求不允许顶部筛选改变其功能权限来源或数据上下文。
        if (resource is "personal" or "games") return;
        if (resource == "platform" && segments.Length > 2 && segments[2] == "organization-applications") resource = "organization-applications";
        if (resource == "configuration" && segments.Length > 2 && segments[2] == "service-files") resource = "service-files";
        if (resource == "system" && segments.Length > 2)
            resource = segments[2] switch { "registration-policy" or "configs" or "appearance" or "runtime-settings" or "runtime-resources" => "system-config", "dictionaries" or "dictionary-types" or "dictionary-definitions" or "dictionary-options" => "dictionary", _ => resource };
        if (!Resources.Contains(resource) && resource is not ("dorp" or "organizations" or "job-maintenance" or "dashboard" or "menu-visits") && request.GetEndpoint()?.Metadata.GetMetadata<API.Infrastructure.ResourcePermissionAttribute>() is null) throw new BusinessException("此接口不允许选择管理组织", HttpStatusCode.Forbidden);
        // 登录组织在本次 JWT 验证中已经校验 不为同一请求重复读取主库
        if (long.TryParse(value, out var loginTarget) && loginTarget == context.LoginOrganizationId) return;
        if (value == "all")
        {
            if (!context.IsAdministrator || request.Request.Method != "GET" || resource is not ("login-logs" or "operation-logs" or "sessions"))
                throw new BusinessException("全部组织仅限平台管理员读取日志或会话", HttpStatusCode.Forbidden);
            using var catalog = factory.Create(factory.CatalogName);
            context.SelectAll((await catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.Enabled && x.IsReady).Select(x => x.Id).ToListAsync()).ToArray());
            return;
        }
        if (!long.TryParse(value, out var id) || await identity.OrganizationAsync(id) is not { Enabled: true } org)
            throw new BusinessException("目标组织不存在或已停用", HttpStatusCode.Forbidden);
        var actor = CurrentUser.ActorId(request) ?? throw new BusinessException("请先登录", HttpStatusCode.Unauthorized);
        if (!context.IsAdministrator && id != context.LoginOrganizationId
            && await identity.MemberAsync(actor, id) is not { Enabled: true })
            throw new BusinessException("没有目标组织的管理资格", HttpStatusCode.Forbidden);
        context.SelectManagementTarget(id, org.DatabaseName);
    }
}

/// <summary>
/// 前端可选组织及目标权限
/// </summary>
/// <param name="Id">组织</param>
/// <param name="Name">名称</param>
/// <param name="Permissions">目标组织权限</param>
public sealed record ManagedOrganizationDto(long Id, string Name, string[] Permissions);
