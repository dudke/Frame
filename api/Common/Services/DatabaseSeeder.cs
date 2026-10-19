using API.Authentication.Repositories;
using API.Infrastructure;
using API.Domains.OrganizationManagement.Services;
using API.Domains.Platform.Dtos;
using API.Domains.Platform.Entities;
using API.Domains.Platform.Services;
using API.Domains.SystemManagement.Entities;
// 公共基础复用 业务规则
using SqlSugar;
namespace API.Common.Services;
/// <summary>
/// 初始账号和菜单定义 不覆盖已有密码
/// </summary>
/// <param name="identity">账号目录</param>
/// <param name="provisioning">组织初始化业务</param>
/// <param name="configuration">初次启动配置</param>
/// <param name="departmentMenus">新增部门菜单初始化</param>
/// <param name="infrastructurePermissions">基础设施菜单权限初始化服务</param>
public sealed class DatabaseSeeder(IdentityRepository identity, OrganizationProvisioningService provisioning, IConfiguration configuration, DepartmentMenuService departmentMenus,
    InfrastructurePermissionService infrastructurePermissions)
{
    /// <summary>
    /// 为已有组织拆分平台管理与系统管理，保留页面主键、按钮及角色授权。
    /// </summary>
    /// <param name="db">已同步结构的组织库</param>
    /// <param name="organizationId">所属组织</param>
    /// <returns>菜单同步任务</returns>
    public static async Task SynchronizeMenuGroupsAsync(SqlSugarClient db, long organizationId)
    {
        await db.Ado.BeginTranAsync();
        try
        {
            await DatabaseFactory.LockTransactionAsync(db, "management:" + organizationId);
            var menus = await db.Queryable<Menu>().Where(x => x.OrganizationId == organizationId).ToListAsync();
            await MergeUserMenusAsync(db, organizationId, menus);
            // 新增个人空间只补菜单定义 不给已有角色自动授予权限 也不恢复已删除节点
            var personalMenus = CreateMenus(organizationId).Where(x => x.Code == "personal" || x.Code == "notes" || x.Code.StartsWith("notes:") || x.Code == "code-generator:delete").ToList();
            foreach (var definition in personalMenus)
            {
                var existing = menus.FirstOrDefault(x => x.Code == definition.Code);
                if (existing is not null) continue;
                var parentCode = definition.Code == "notes" ? "personal" : definition.Code.Contains(':') ? definition.Code.Split(':')[0] : null;
                if (parentCode is not null)
                {
                    var parent = menus.FirstOrDefault(x => x.Code == parentCode && !x.IsDeleted);
                    if (parent is null) continue;
                    definition.ParentId = parent.Id;
                }
                await db.Insertable(definition).ExecuteCommandAsync();
                menus.Add(definition);
            }
            // 只重命名框架默认菜单 保留路由 主键 权限及用户自定义名称
            await db.Updateable<Menu>().SetColumns(x => x.Name == "上线记录")
                .Where(x => x.OrganizationId == organizationId && x.Code == "login-logs" && x.Name == "登录日志").ExecuteCommandAsync();
            var system = menus.FirstOrDefault(x => !x.IsDeleted && x.Code == "system" && x.Kind == "directory");
            // 兼容旧版曾把 system 目录直接重命名为平台管理的情况。
            if (system?.Name == "平台管理")
                await db.Updateable<Menu>().SetColumns(x => new Menu { Name = "系统管理", UpdatedAt = DateTime.UtcNow })
                    .Where(x => x.Id == system.Id).ExecuteCommandAsync();
            var platform = menus.FirstOrDefault(x => x.Code == "platform");
            var pages = menus.Where(x => !x.IsDeleted && x.Kind == "menu" && (x.Code == "organizations" || x.Code == "code-generator")).ToArray();
            if (platform is null && pages.Length > 0)
            {
                platform = new Menu { Code = "platform", Name = "平台管理", Kind = "directory", OrganizationId = organizationId, Sort = 0 };
                await db.Insertable(platform).ExecuteCommandAsync();
            }
            // 不恢复用户已删除或修改用途的同名目录，也不覆盖自定义页面层级。
            if (platform is { IsDeleted: false, Kind: "directory" })
            {
                var legacyGroups = menus.Where(x => !x.IsDeleted && x.Kind == "directory" && (x.Code == "system" || x.Code == "organization"))
                    .Select(x => x.Id).ToHashSet();
                foreach (var page in pages.Where(x => x.ParentId is null || legacyGroups.Contains(x.ParentId.Value)))
                    await db.Updateable<Menu>().SetColumns(x => new Menu { ParentId = platform.Id, UpdatedAt = DateTime.UtcNow })
                        .Where(x => x.Id == page.Id).ExecuteCommandAsync();
            }
            await db.Updateable<Menu>().SetColumns(x => x.Sort == 999)
                .Where(x => !x.IsDeleted && x.OrganizationId == organizationId && x.Code == "positions").ExecuteCommandAsync();
            // 同步内置页面路径 保留菜单主键和角色授权
            var pageCodes = CreateMenus(organizationId).Where(x => x.Kind == "menu").Select(x => x.Code).ToHashSet();
            foreach (var menu in menus.Where(x => !x.IsDeleted && x.Kind == "menu" && pageCodes.Contains(x.Code)))
            {
                var route = PagePath(menu.Code);
                if (route != menu.Path) await db.Updateable<Menu>().SetColumns(x => x.Path == route).Where(x => x.Id == menu.Id).ExecuteCommandAsync();
            }
            await db.Ado.CommitTranAsync();
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }

    /// <summary>
    /// 合并组织成员入口 将已有角色授权逐动作迁移到用户维护
    /// </summary>
    /// <param name="db">当前组织事务连接</param>
    /// <param name="organizationId">组织标识</param>
    /// <param name="menus">已有菜单定义</param>
    /// <returns>迁移任务</returns>
    private static async Task MergeUserMenusAsync(SqlSugarClient db, long organizationId, List<Menu> menus)
    {
        var old = menus.Where(x => !x.IsDeleted && (x.Code == "organization-members" || x.Code.StartsWith("organization-members:"))).ToArray();
        if (old.Length == 0) return;
        var definitions = CreateMenus(organizationId);
        var page = menus.FirstOrDefault(x => x.Code == "users");
        if (page is { IsDeleted: true })
        {
            var removedIds = old.Select(x => x.Id).ToArray();
            await db.Updateable<Menu>().SetColumns(x => new Menu { IsDeleted = true, UpdatedAt = DateTime.UtcNow })
                .Where(x => x.OrganizationId == organizationId && removedIds.Contains(x.Id)).ExecuteCommandAsync();
            return;
        }
        if (page is null)
        {
            page = definitions.First(x => x.Code == "users");
            page.ParentId = menus.FirstOrDefault(x => x.Code == "system" && !x.IsDeleted)?.Id;
            await db.Insertable(page).ExecuteCommandAsync();
            menus.Add(page);
        }
        foreach (var node in old.Where(x => x.Enabled))
        {
            var code = node.Code.Replace("organization-members", "users", StringComparison.Ordinal);
            var target = menus.FirstOrDefault(x => x.Code == code);
            if (target is null)
            {
                var definition = definitions.FirstOrDefault(x => x.Code == code);
                if (definition is null) continue;
                definition.ParentId = page.Id;
                await db.Insertable(definition).ExecuteCommandAsync();
                menus.Add(definition); target = definition;
            }
            if (target.IsDeleted || !target.Enabled) continue;
            var grants = await db.Queryable<RoleMenu>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId && x.MenuId == node.Id).ToListAsync();
            foreach (var grant in grants)
                if (!await db.Queryable<RoleMenu>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId && x.RoleId == grant.RoleId && x.MenuId == target.Id).AnyAsync())
                    await db.Insertable(new RoleMenu { RoleId = grant.RoleId, MenuId = target.Id, OrganizationId = organizationId }).ExecuteCommandAsync();
        }
        var ids = old.Select(x => x.Id).ToArray();
        await db.Updateable<Menu>().SetColumns(x => new Menu { IsDeleted = true, UpdatedAt = DateTime.UtcNow })
            .Where(x => x.OrganizationId == organizationId && ids.Contains(x.Id)).ExecuteCommandAsync();
    }
    /// <summary>
    /// 内置菜单路径与所属功能模块一致
    /// </summary>
    /// <param name="code">页面功能编码</param>
    /// <returns>页面路径</returns>
    public static string PagePath(string code) => "/" + (code switch
    {
        "notes" => "personal",
        "organizations" or "code-generator" => "platform",
        "departments" or "positions" => "organization",
        "audit-logs" or "exception-logs" or "login-logs" or "operation-logs" or "job-logs" => "logs",
        "system-config" or "language-resources" or "dictionary" or "mail" or "rabbitmq" or "redis" or "scheduled-jobs" => "configuration",
        _ => "system"
    }) + "/" + code;

    /// <summary>
    /// 第一次启动创建默认组织库和全局管理员
    /// </summary>
    /// <returns>初始化任务</returns>
    public async Task SeedAsync()
    {
        if (!configuration.GetValue<bool>("Bootstrap:Enabled")) return;
        var name = configuration["Bootstrap:AdminUserName"] ?? throw new InvalidOperationException("缺少初始账号");
        if (!await identity.UserNameReservedAsync(name.ToUpperInvariant())) await provisioning.BootstrapAsync(name, configuration["Bootstrap:AdminPassword"] ?? throw new InvalidOperationException("缺少初始密码"));
        var code = configuration["Bootstrap:DefaultOrganizationCode"] ?? "demo";
        if (!await identity.OrganizationCodeReservedAsync(code))
            await provisioning.CreateAsync(new OrganizationDto { Code = code, Name = configuration["Bootstrap:DefaultOrganizationName"] ?? "演示组织" });
        await departmentMenus.SeedAsync();
        await infrastructurePermissions.SeedAsync();
    }
    /// <summary>
    /// 生成组织专属目录 菜单和按钮
    /// </summary>
    /// <param name="organizationId">组织标识</param>
    /// <returns>菜单树平面集合</returns>
    public static List<Menu> CreateMenus(long organizationId)
    {
        var result = new List<Menu>();
        var groups = new Dictionary<string, Menu>();
        foreach (var (code, name) in new[] { ("platform", "平台管理"), ("system", "系统管理"), ("organization", "组织管理"), ("logs", "日志审计"), ("personal", "个人空间") })
        {
            var directory = new Menu { Name = name, Code = code, Kind = "directory", OrganizationId = organizationId, Sort = groups.Count };
            result.Add(directory);
            groups[code] = directory;
        }
        foreach (var (code, name, group) in new[] { ("users", "用户维护", "system"), ("roles", "角色维护", "system"), ("menus", "菜单维护", "system"), ("code-generator", "代码生成器", "platform"),
            ("organizations", "组织维护", "platform"), ("positions", "岗位维护", "organization"), ("departments", "部门维护", "organization"), ("sessions", "登录会话管理", "system"), ("login-logs", "上线记录", "logs"), ("operation-logs", "操作审计", "logs"), ("notes", "每日便签", "personal") })
        {
            var page = new Menu { Name = name, Code = code, Kind = "menu", ParentId = groups[group].Id, Path = PagePath(code),
                PermissionCode = code + ":read", OrganizationId = organizationId, Sort = code == "positions" ? 999 : 0 };
            result.Add(page);
            if (group == "logs") continue;
            if (code == "code-generator") { foreach (var (action, label) in new[] { ("create", "生成代码"), ("delete", "删除") }) result.Add(new Menu { Name = label, Code = code + ":" + action, PermissionCode = code + ":" + action, Kind = "button", ParentId = page.Id, OrganizationId = organizationId }); continue; }
            var actions = new List<(string, string)> { ("create", "新增"), ("update", "修改"), ("delete", "删除"), ("import", "导入"), ("export", "导出") };
            if (code == "organizations") actions.RemoveAll(x => x.Item1 == "import" || x.Item1 == "delete");
            if (code == "sessions") actions = [("delete", "撤销会话")];
            if (code == "users") actions.AddRange([("reset-password", "重置密码"), ("assign-roles", "分配角色")]);
            if (code == "roles") actions.Add(("assign-menus", "分配菜单"));
            foreach (var (action, label) in actions) result.Add(new Menu { Name = label, Code = code + ":" + action,
                PermissionCode = code + ":" + action, Kind = "button", ParentId = page.Id, OrganizationId = organizationId });
        }
        return result;
    }
}
