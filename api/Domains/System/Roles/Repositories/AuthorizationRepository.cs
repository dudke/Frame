// 页面路由 /system/roles
using API.Authentication.Services;
using API.Common.Services;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
// 系统用户角色和菜单 持久化边界
using API.Infrastructure;
using SqlSugar;
using API.Tools.Common;
namespace API.Domains.SystemManagement.Repositories;
/// <summary>
/// 系统授权仓储 角色与菜单只在本次登录的组织库操作
/// </summary>
/// <param name="connections">主库与组织库边界</param>
/// <param name="http">审计执行者</param>
/// <param name="organization">登录组织</param>
/// <param name="factory">用于校验个人空间账号有效角色的连接工厂。</param>
public sealed class AuthorizationRepository(DatabaseConnections connections, IHttpContextAccessor http, OrganizationContext organization, DatabaseFactory factory)
{
    /// <summary>
    /// 当前请求使用的组织数据库连接
    /// </summary>
    private SqlSugarClient tenant => connections.Tenant;
    /// <summary>
    /// 判断角色是否仍被有效账号使用 删除账号后的历史关联不阻止角色删除
    /// </summary>
    /// <param name="roleId">角色标识</param>
    /// <returns>是否仍在使用</returns>
    public async Task<bool> RoleInUseAsync(long roleId)
    {
        var ids = await tenant.Queryable<UserRole>().Where(x => !x.IsDeleted && x.RoleId == roleId).Select(x => x.UserId).ToListAsync();
        var organizationId = organization.RequiredId;
        return ids.Count > 0 && await connections.Catalog.Queryable<OrganizationMember>().Where(x => !x.IsDeleted
            && x.OrganizationId == organizationId && ids.Contains(x.UserId)
            && SqlFunc.Subqueryable<User>().Where(u => !u.IsDeleted && u.Id == x.UserId).Any()).AnyAsync();
    }
    /// <summary>
    /// 当前组织的有效角色 管理员不依赖角色授权
    /// </summary>
    /// <param name="userId">账号</param>
    /// <returns>角色集合</returns>
    public Task<List<Role>> RolesAsync(long userId)
    {
        var id = organization.RequiredId;
        return tenant.Queryable<Role>().Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == id && SqlFunc.Subqueryable<UserRole>()
            .Where(link => !link.IsDeleted && link.OrganizationId == id && link.UserId == userId && link.RoleId == x.Id).Any()).ToListAsync();
    }
    /// <summary>
    /// 有效菜单与按钮 管理员读取选定组织导航 普通账号读取已分配节点
    /// </summary>
    /// <param name="roleIds">有效角色</param>
    /// <returns>菜单集合</returns>
    public Task<List<Menu>> MenusAsync(long[] roleIds)
    {
        var id = organization.RequiredId;
        var query = tenant.Queryable<Menu>().Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == id);
        if (!organization.IsAdministrator) query = query.Where(x => SqlFunc.Subqueryable<RoleMenu>().Where(link => !link.IsDeleted && link.OrganizationId == id && roleIds.Contains(link.RoleId) && link.MenuId == x.Id).Any());
        return query.OrderBy(x => x.Sort).ToListAsync();
    }
    /// <summary>个人空间和后台任务复用普通角色菜单；仅读取启用账号的有效组织成员关系与角色，不跨请求缓存。</summary>
    /// <param name="userId">目标账号。</param>
    /// <param name="administrator">已经验证的管理员状态。</param>
    /// <param name="organizationId">指定会话组织，零或空表示个人空间。</param>
    public async Task<List<Menu>> AccountMenusAsync(long userId,bool administrator=false,long? organizationId=null)
    {
        var definitions=DatabaseSeeder.CreateMenus(0).ToList();
        var roots=definitions.Where(x=>x.Code is "personal" or "games").Select(x=>x.Id).ToHashSet();
        var previous=-1;
        while(previous!=roots.Count){previous=roots.Count;foreach(var row in definitions.Where(x=>x.ParentId!=null && roots.Contains(x.ParentId.Value)))roots.Add(row.Id);}
        definitions=definitions.Where(x=>roots.Contains(x.Id)).ToList();
        if(administrator)return definitions;
        var selectedOrganization=organizationId.GetValueOrDefault();
        var organizations=await connections.Catalog.Queryable<Organization>().Where(x=>!x.IsDeleted && x.Enabled && x.IsReady &&
            SqlFunc.Subqueryable<OrganizationMember>().Where(m=>!m.IsDeleted && m.Enabled && m.UserId==userId && m.OrganizationId==x.Id).Any())
            .WhereIF(selectedOrganization>0,x=>x.Id==selectedOrganization).Select(x=>new{x.Id,x.DatabaseName}).ToListAsync();
        var granted=new HashSet<string>(StringComparer.Ordinal);
        foreach(var org in organizations)
        {
            using var db=factory.Create(org.DatabaseName);
            var codes=await db.Queryable<Menu>().InnerJoin<RoleMenu>((m,link)=>m.Id==link.MenuId)
                .InnerJoin<Role>((m,link,role)=>role.Id==link.RoleId).InnerJoin<UserRole>((m,link,role,assigned)=>assigned.RoleId==role.Id)
                .Where((m,link,role,assigned)=>!m.IsDeleted && m.Enabled && m.OrganizationId==org.Id && !link.IsDeleted && link.OrganizationId==org.Id
                    && !role.IsDeleted && role.Enabled && role.OrganizationId==org.Id && !assigned.IsDeleted && assigned.OrganizationId==org.Id && assigned.UserId==userId)
                .Select((m,link,role,assigned)=>new{m.Code,m.PermissionCode}).Distinct().ToListAsync();
            granted.UnionWith(codes.Where(item=>AccountFeatureMenus.IsPermission(item.PermissionCode)).Select(item=>item.Code));
        }
        var selected=definitions.Where(x=>x.PermissionCode.Length>0 && granted.Contains(x.Code)).ToList();
        foreach(var item in selected.ToArray())for(var parent=item.ParentId;parent!=null;){var node=definitions.FirstOrDefault(x=>x.Id==parent);if(node==null)break;if(node.Kind=="directory" && selected.All(x=>x.Id!=node.Id))selected.Add(node);parent=node.ParentId;}
        return selected;
    }
    /// <summary>
    /// 单次查询哪些角色授予目标资源动作 避免逐角色读取菜单
    /// </summary>
    /// <param name="roleIds">当前有效角色</param>
    /// <param name="resource">资源编码</param>
    /// <returns>授予资源动作的角色标识</returns>
    public async Task<long[]> GrantedRoleIdsAsync(long[] roleIds, string resource)
    {
        if (roleIds.Length == 0) return [];
        var prefix = resource + ":";
        var org = organization.RequiredId;
        return (await tenant.Queryable<RoleMenu>().InnerJoin<Menu>((link, menu) => link.MenuId == menu.Id)
            .Where((link, menu) => !link.IsDeleted && link.OrganizationId == org && roleIds.Contains(link.RoleId)
                && !menu.IsDeleted && menu.Enabled && menu.OrganizationId == org && menu.PermissionCode.StartsWith(prefix))
            .Select((link, menu) => link.RoleId).Distinct().ToListAsync()).ToArray();
    }
    /// <summary>
    /// 替换用户角色 每个关联均带所属组织
    /// </summary>
    /// <param name="userId">账号</param>
    /// <param name="ids">角色</param>
    /// <param name="organizationId">目标组织</param>
    /// <returns>保存任务</returns>
    public async Task SetUserRolesAsync(long userId, long[] ids, long? organizationId = null)
    {
        var org = organizationId ?? organization.RequiredId;
        await tenant.Updateable<UserRole>().SetColumns(x => new UserRole { IsDeleted = true, UpdatedAt = DateTime.UtcNow }).Where(x => x.UserId == userId && x.OrganizationId == org && !x.IsDeleted).ExecuteCommandAsync();
        if (ids.Length > 0) await tenant.Insertable(ids.Select(id => new UserRole { UserId = userId, RoleId = id, OrganizationId = org, CreatedByUserId = CurrentUser.ActorId(http.HttpContext) }).ToArray()).ExecuteCommandAsync();
    }
    /// <summary>
    /// 替换角色菜单 每个关联均带所属组织
    /// </summary>
    /// <param name="roleId">角色</param>
    /// <param name="ids">菜单节点</param>
    /// <param name="organizationId">目标组织</param>
    /// <returns>保存任务</returns>
    public async Task SetRoleMenusAsync(long roleId, long[] ids, long? organizationId = null)
    {
        var org = organizationId ?? organization.RequiredId;
        await tenant.Updateable<RoleMenu>().SetColumns(x => new RoleMenu { IsDeleted = true, UpdatedAt = DateTime.UtcNow }).Where(x => x.RoleId == roleId && x.OrganizationId == org && !x.IsDeleted).ExecuteCommandAsync();
        if (ids.Length > 0) await tenant.Insertable(ids.Select(id => new RoleMenu { RoleId = roleId, MenuId = id, OrganizationId = org, CreatedByUserId = CurrentUser.ActorId(http.HttpContext) }).ToArray()).ExecuteCommandAsync();
    }
    /// <summary>
    /// 读取已校验所属对象的关联
    /// </summary>
    /// <param name="kind">关联类别</param>
    /// <param name="ownerId">所属对象</param>
    /// <returns>当前关联标识</returns>
    public Task<List<long>> RelationIdsAsync(string kind, long ownerId) => kind switch
    {
        "roles" => tenant.Queryable<UserRole>().Where(x => !x.IsDeleted && x.UserId == ownerId).Select(x => x.RoleId).ToListAsync(),
        "menus" => tenant.Queryable<RoleMenu>().Where(x => !x.IsDeleted && x.RoleId == ownerId).Select(x => x.MenuId).ToListAsync(),
        _ => throw new BusinessException("未知关联")
    };
}
