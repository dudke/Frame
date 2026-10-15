using API.Entities;
using API.Infrastructure;
using API.Repositories;
using API.Tools.Common;
using SqlSugar;

namespace API.Services;

/// <summary>
/// 请求级组织管理边界 目标角色权限来自目标组织库
/// </summary>
public sealed class OrganizationAccessService(DatabaseFactory factory, IdentityRepository identity,
    OrganizationContext context, IHttpContextAccessor http)
{
    /// <summary>
    /// 允许显式选择管理组织的资源 不扩展到业务与认证接口
    /// </summary>
    public static readonly string[] Resources = ["organization-members", "sessions", "login-logs", "operation-logs", "roles", "menus", "departments", "positions", "users", "mail", "redis", "redis-test", "scheduled-jobs", "job-logs", "audit-logs", "exception-logs", "files", "code-generator", "system-config", "dictionary", "language-resources"];
    /// <summary>
    /// 跨组织导航只声明可打开的资源 不把动作权限合并到登录组织
    /// </summary>
    /// <returns>资源编码</returns>
    public async Task<string[]> ManagementResourcesAsync()
    {
        if (context.IsAdministrator) return Resources;
        var actor = CurrentUser.ActorId(http.HttpContext) ?? throw new BusinessException("请先登录", HttpStatusCode.Unauthorized);
        using var catalog = factory.Create(factory.CatalogName);
        var organizations = await catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.Enabled && x.IsReady
            && SqlFunc.Subqueryable<OrganizationMember>().Where(m => !m.IsDeleted && m.Enabled && m.IsOrganizationAdministrator && m.UserId == actor && m.OrganizationId == x.Id).Any()).ToListAsync();
        var result = new HashSet<string>();
        foreach (var org in organizations)
        {
            var permissions = await PermissionsAsync(actor, org);
            foreach (var resource in Resources) if (permissions.Contains(resource + ":read")) result.Add(resource);
        }
        return result.ToArray();
    }
    /// <summary>
    /// 返回允许选择的组织及该组织动作权限
    /// </summary>
    /// <param name="resource">管理资源</param>
    /// <returns>组织选项</returns>
    public async Task<List<ManagedOrganizationDto>> OptionsAsync(string resource)
    {
        if (resource != "global" && !Resources.Contains(resource)) throw new BusinessException("不支持此资源的组织筛选");
        var actor = CurrentUser.ActorId(http.HttpContext) ?? throw new BusinessException("请先登录", HttpStatusCode.Unauthorized);
        using var catalog = factory.Create(factory.CatalogName);
        var rows = await catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.Enabled && x.IsReady).OrderBy(x => x.Name).ToListAsync();
        var result = new List<ManagedOrganizationDto>();
        foreach (var org in rows)
        {
            if (!context.IsAdministrator && org.Id != context.LoginOrganizationId
                && await identity.MemberAsync(actor, org.Id) is not { IsOrganizationAdministrator: true }) continue;
            var permissions = context.IsAdministrator ? Array.Empty<string>() : await PermissionsAsync(actor, org);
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
        var roles = await db.Queryable<Role>().Where(r => !r.IsDeleted && r.Enabled && r.OrganizationId == org.Id
            && SqlFunc.Subqueryable<UserRole>().Where(ur => !ur.IsDeleted && ur.OrganizationId == org.Id && ur.UserId == userId && ur.RoleId == r.Id).Any())
            .Select(r => r.Id).ToListAsync();
        if (roles.Count == 0) return [];
        return (await db.Queryable<Menu>().Where(m => !m.IsDeleted && m.Enabled && m.OrganizationId == org.Id
            && SqlFunc.Subqueryable<RoleMenu>().Where(rm => !rm.IsDeleted && rm.OrganizationId == org.Id && roles.Contains(rm.RoleId) && rm.MenuId == m.Id).Any())
            .Select(m => m.PermissionCode).ToListAsync()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToArray();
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
        if (resource == "system" && segments.Length > 2)
            resource = segments[2] switch { "configs" or "appearance" or "runtime-settings" => "system-config", "dictionaries" or "dictionary-types" or "dictionary-definitions" or "dictionary-options" => "dictionary", _ => resource };
        if (!Resources.Contains(resource) && resource is not ("dorp" or "organizations" or "job-maintenance" or "dashboard") && request.GetEndpoint()?.Metadata.GetMetadata<API.Infrastructure.ResourcePermissionAttribute>() is null) throw new BusinessException("此接口不允许选择管理组织", HttpStatusCode.Forbidden);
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
            && await identity.MemberAsync(actor, id) is not { IsOrganizationAdministrator: true })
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
