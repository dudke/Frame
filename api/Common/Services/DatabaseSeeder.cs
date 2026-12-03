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
    /// 为已有组织拆分平台管理与系统管理 保留页面主键 按钮及角色授权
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
            await SynchronizeAccountingMenusAsync(db, organizationId, menus);
            // 新增个人空间只补菜单定义 不给已有角色自动授予权限 也不恢复已删除节点
            var personalMenus = CreateMenus(organizationId).Where(x => x.Code == "couple" || x.Code.StartsWith("couple:") || x.Code == "personal" || x.Code == "notes" || x.Code.StartsWith("notes:") && x.Code != "notes:move" || x.Code == "accounting" || x.Code.StartsWith("accounting:") || x.Code == "code-generator:delete").ToList();
            foreach (var definition in personalMenus)
            {
                var existing = menus.FirstOrDefault(x => x.Code == definition.Code);
                if (existing is not null) continue;
                var parentCode = definition.Code == "accounting" ? "accounting-group" : definition.Code is "notes" or "couple" ? "personal" : definition.Code.Contains(':') ? definition.Code.Split(':')[0] : null;
                if (parentCode is not null)
                {
                    var parent = menus.FirstOrDefault(x => x.Code == parentCode && !x.IsDeleted);
                    if (parent is null) continue;
                    definition.ParentId = parent.Id;
                }
                await db.Insertable(definition).ExecuteCommandAsync();
                menus.Add(definition);
            }
            var accountsPage = menus.FirstOrDefault(x => x.Code == "accounting-accounts" && !x.IsDeleted);
            if (accountsPage != null && menus.All(x => x.Code != "accounting-accounts:share"))
                await db.Insertable(new Menu { Code = "accounting-accounts:share", Name = "共享账本", Kind = "button", ParentId = accountsPage.Id, PermissionCode = "accounting-accounts:share", OrganizationId = organizationId }).ExecuteCommandAsync();
            await SynchronizeNoteMenusAsync(db, organizationId, menus);
            await SynchronizeCoupleMenusAsync(db, organizationId, menus);
            await SynchronizeAccountFeatureMenusAsync(db,organizationId,menus);
            foreach (var (code, oldName, newName) in new[] { ("news-group", "资讯", "热点咨询"), ("news-github", "GitHub 每日热点", "GitHub"), ("news-chatgpt", "ChatGPT 重点资讯", "ChatGPT") })
                await db.Updateable<Menu>().SetColumns(x => x.Name == newName).Where(x => x.OrganizationId == organizationId && x.Code == code && x.Name == oldName && !x.IsDeleted).ExecuteCommandAsync();
            // 下线私密备注 不改变其他菜单和按钮授权 保留历史记录
            await db.Updateable<Menu>().SetColumns(x => new Menu { IsDeleted = true, UpdatedAt = DateTime.UtcNow })
                .Where(x => x.OrganizationId == organizationId && x.Code == "couple-memo" && !x.IsDeleted).ExecuteCommandAsync();
            await db.Updateable<Menu>().SetColumns(x => x.Name == "生理周期")
                .Where(x => x.OrganizationId == organizationId && x.Code == "couple-period" && x.Name == "经期关怀").ExecuteCommandAsync();
            // 只重命名默认情侣菜单 保留主键及角色授权
            await db.Updateable<Menu>().SetColumns(x => new Menu { Name = "共享空间", UpdatedAt = DateTime.UtcNow })
                .Where(x => x.OrganizationId == organizationId && x.Code == "couple" && x.Kind == "menu" && !x.IsDeleted && x.Name == "情侣空间").ExecuteCommandAsync();
            // 只重命名框架默认菜单 保留路由 主键 权限及用户自定义名称
            await db.Updateable<Menu>().SetColumns(x => x.Name == "上线记录")
                .Where(x => x.OrganizationId == organizationId && x.Code == "login-logs" && x.Name == "登录日志").ExecuteCommandAsync();
            var system = menus.FirstOrDefault(x => !x.IsDeleted && x.Code == "system" && x.Kind == "directory");
            // 兼容旧版曾把 system 目录直接重命名为平台管理的情况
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
            // 不恢复用户已删除或修改用途的同名目录 也不覆盖自定义页面层级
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
            // 同步内置标题并保留菜单标识及原授权
            foreach (var page in menus.Where(x => !x.IsDeleted && (x.Code == "couple-question" || x.Code == "couple-profile")))
            {
                var title = page.Code == "couple-question" ? "自由问答" : "个人档案";
                if (page.Name is "情侣问答" or "共享档案" or "本人共享档案")
                    await db.Updateable<Menu>().SetColumns(x => new Menu { Name = title }).Where(x => x.Id == page.Id).ExecuteCommandAsync();
            }
            // 同步内置页面路径 保留菜单主键和角色授权
            var pageCodes = CreateMenus(organizationId).Where(x => x.Kind == "menu").Select(x => x.Code).ToHashSet();
            foreach (var menu in menus.Where(x => !x.IsDeleted && x.Kind == "menu" && pageCodes.Contains(x.Code)))
            {
                var route = PagePath(menu.Code);
                var component = PageComponent(route);
                if (route != menu.Path || menu.Component != component)
                    await db.Updateable<Menu>().SetColumns(x => new Menu { Path = route, Component = component }).Where(x => x.Id == menu.Id).ExecuteCommandAsync();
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
    public static string PagePath(string code) => code switch
    {
        "couple-calendar" => "/personal/couple/calendar?tab=calendar",
        "couple-anniversary" => "/personal/couple/calendar?tab=anniversary",
        "couple-birthday" => "/personal/couple/calendar?tab=birthday",
        "couple-event" => "/personal/couple/calendar?tab=event",
        "couple-wish" => "/personal/couple/plans?tab=wish",
        "couple-checklist" => "/personal/couple/plans?tab=checklist",
        "couple-gift" => "/personal/couple/plans?tab=gift",
        "couple-profile" => "/personal/couple/profile?tab=profile",
        _ => AccountFeatureMenus.PagePath(code) ?? OriginalPagePath(code)
    };
    /// <summary>
    /// 从业务路由取得实际 Vue 页面 路由参数只负责页内选择
    /// </summary>
    /// <param name="path">完整页面地址</param>
    /// <returns>相对 views 的入口文件</returns>
    public static string PageComponent(string path)
    {
        var page = path.Split('?')[0].Trim('/');
        if (page is "personal/news/github" or "personal/news/chatgpt") return "Personal/News/index.vue";
        return string.Join("/", page.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(segment => char.ToUpperInvariant(segment[0]) + segment[1..])) + "/index.vue";
    }
    /// <summary>
    /// 独立功能页面路径
    /// </summary>
    /// <param name="code">功能编码</param>
    /// <returns>页面路径</returns>
    private static string OriginalPagePath(string code) => code.StartsWith("couple-", StringComparison.Ordinal) ? "/personal/couple/" + code[7..] : "/" + (code switch
    {
        "couple" or "notes" or "notebooks" or "note-history" or "accounting" or "accounting-overview" or "accounting-accounts" or "accounting-categories" or "accounting-templates" or "accounting-currencies" => "personal",
        "organization-applications" or "organizations" or "code-generator" => "platform",
        "departments" or "positions" => "organization",
        "audit-logs" or "exception-logs" or "login-logs" or "operation-logs" or "job-logs" => "logs",
        "service-files" or "system-config" or "language-resources" or "dictionary" or "mail" or "rabbitmq" or "redis" or "scheduled-jobs" => "configuration",
        _ => "system"
    }) + "/" + (code switch
    {
        "couple" => "couple/home", "notes" => "notes/entries", "notebooks" => "notes/notebooks", "note-history" => "notes/history",
        "accounting" => "accounting/entries", "accounting-overview" => "accounting/overview",
        "accounting-accounts" => "accounting/accounts", "accounting-categories" => "accounting/categories",
        "accounting-templates" => "accounting/templates", "accounting-currencies" => "accounting/currencies", _ => code
    });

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
            ("organization-applications", "组织申请记录", "platform"), ("organizations", "组织维护", "platform"), ("positions", "岗位维护", "organization"), ("departments", "部门维护", "organization"), ("sessions", "登录会话管理", "system"), ("login-logs", "上线记录", "logs"), ("operation-logs", "操作审计", "logs"), ("notes", "每日便签", "personal"), ("accounting", "个人记账", "personal") })
        {
            var page = new Menu { Name = name, Code = code, Kind = "menu", ParentId = groups[group].Id, Path = PagePath(code),
                PermissionCode = code + ":read", OrganizationId = organizationId, Sort = code == "positions" ? 999 : 0 };
            result.Add(page);
            if (group == "logs") continue;
            if (code == "organization-applications") { result.Add(new Menu { Name = "审核组织申请", Code = code + ":review", PermissionCode = code + ":review", Kind = "button", ParentId = page.Id, OrganizationId = organizationId }); continue; }
            if (code == "code-generator") { foreach (var (action, label) in new[] { ("create", "生成代码"), ("delete", "删除") }) result.Add(new Menu { Name = label, Code = code + ":" + action, PermissionCode = code + ":" + action, Kind = "button", ParentId = page.Id, OrganizationId = organizationId }); continue; }
            var actions = new List<(string, string)> { ("create", "新增"), ("update", "修改"), ("delete", "删除"), ("import", "导入"), ("export", "导出") };
            if (code == "organizations") actions.RemoveAll(x => x.Item1 == "import" || x.Item1 == "delete");
            if (code == "sessions") actions = [("delete", "撤销会话")];
            if (code is "notes" or "accounting") actions.Add(("view-others", "查看他人"));
            if (code == "users") actions.AddRange([("reset-password", "重置密码"), ("assign-roles", "分配角色")]);
            if (code == "roles") actions.Add(("assign-menus", "分配菜单"));
            foreach (var (action, label) in actions) result.Add(new Menu { Name = label, Code = code + ":" + action,
                PermissionCode = code + ":" + action, Kind = "button", ParentId = page.Id, OrganizationId = organizationId });
        }
        var notes = result.First(x => x.Code == "notes");
        notes.Name = "全部便签";
        notes.Sort = 1;
        var notesGroup = new Menu { Code = "notes-group", Name = "个人便签", Kind = "directory", ParentId = groups["personal"].Id, OrganizationId = organizationId };
        result.Add(notesGroup);
        notes.ParentId = notesGroup.Id;
        var notebooks = new Menu { Code = "notebooks", Name = "我的便签本", Kind = "menu", ParentId = notesGroup.Id,
            Path = PagePath("notebooks"), PermissionCode = "notebooks:read", OrganizationId = organizationId, Sort = 0 };
        result.Add(notebooks);
        foreach (var (action, label) in new[] { ("create", "新增"), ("update", "重命名"), ("delete", "删除"), ("share", "共享便签本") })
            result.Add(new Menu { Code = "notebooks:" + action, Name = label, Kind = "button", ParentId = notebooks.Id,
                PermissionCode = "notebooks:" + action, OrganizationId = organizationId });
        result.Add(new Menu { Code = "notes:move", Name = "移动", Kind = "button", ParentId = notes.Id,
            PermissionCode = "notes:move", OrganizationId = organizationId });
        result.Add(new Menu { Code = "note-history", Name = "历史记录", Kind = "menu", ParentId = notesGroup.Id,
            Path = PagePath("note-history"), PermissionCode = "note-history:read", OrganizationId = organizationId, Sort = 2 });
        var accounting = result.First(x => x.Code == "accounting");
        accounting.Name = "记账流水";
        var accountingGroup = new Menu { Code = "accounting-group", Name = "个人记账", Kind = "directory", ParentId = groups["personal"].Id, OrganizationId = organizationId };
        result.Add(accountingGroup); accounting.ParentId = accountingGroup.Id;
        foreach (var (code, name) in new[] { ("accounting-overview", "收支概览"), ("accounting-accounts", "我的账户"), ("accounting-categories", "分类与预算"), ("accounting-templates", "快捷模板"), ("accounting-currencies", "汇率维护") })
        {
            var page = new Menu { Code = code, Name = name, Kind = "menu", ParentId = accountingGroup.Id, Path = PagePath(code),
                PermissionCode = code + ":read", OrganizationId = organizationId };
            result.Add(page);
            if (code == "accounting-currencies")
                foreach (var (action, label) in new[] { ("create", "新增"), ("update", "编辑") })
                    result.Add(new Menu { Code = code + ":" + action, Name = label, Kind = "button", ParentId = page.Id, PermissionCode = code + ":" + action, OrganizationId = organizationId });
            if (code == "accounting-accounts") result.Add(new Menu { Name = "共享账本", Code = code + ":share", Kind = "button", ParentId = page.Id, PermissionCode = code + ":share", OrganizationId = organizationId });
            if (code is "accounting-accounts" or "accounting-categories" or "accounting-templates")
                foreach (var (action, label) in new[] { ("create", "新增"), ("update", "编辑"), ("delete", "删除") })
                    result.Add(new Menu { Code = code + ":" + action, Name = label, Kind = "button", ParentId = page.Id, PermissionCode = code + ":" + action, OrganizationId = organizationId });
        }
        var coupleGroup = new Menu { Code = "couple-group", Name = "共享空间", Kind = "directory", ParentId = groups["personal"].Id, OrganizationId = organizationId };
        result.Add(coupleGroup);
        var couple = new Menu { Code = "couple", Name = "空间概览", Kind = "menu", ParentId = coupleGroup.Id,
            Path = PagePath("couple"), PermissionCode = "couple:read", OrganizationId = organizationId };
        result.Add(couple);
        foreach (var (section, title) in new[] { ("calendar", "共同日历"), ("anniversary", "纪念日"), ("birthday", "生日"), ("event", "日程安排"), ("period", "生理周期"), ("pregnancy", "孕期记录"), ("wish", "共同心愿"), ("gift", "惊喜与礼物计划"), ("capsule", "时间胶囊"), ("question", "自由问答"), ("checklist", "共同清单"), ("album", "回忆册"), ("profile", "个人档案"), ("reminders", "提醒中心") })
            result.Add(new Menu { Code = "couple-" + section, Name = title, Kind = "menu", ParentId = coupleGroup.Id, Path = PagePath("couple-" + section), PermissionCode = "couple:read", OrganizationId = organizationId });
        foreach (var (action, label) in new[] { ("create", "新增"), ("update", "编辑与分享"), ("delete", "删除"), ("invite", "邀请与接受"), ("unbind", "解除绑定"), ("respond", "互动与清单协作"), ("export", "打印回忆册") })
            result.Add(new Menu { Code = "couple:" + action, Name = label, Kind = "button", ParentId = couple.Id,
                PermissionCode = "couple:" + action, OrganizationId = organizationId });
        AccountFeatureMenus.Add(result, organizationId);
        foreach (var page in result.Where(x => x.Kind == "menu"))
            page.Component = PageComponent(page.Path);
        return result;
    }

    // 只补齐普通角色维护所需的菜单定义；不恢复删除节点，不迁移或补授旧个人授权。
    private static async Task SynchronizeAccountFeatureMenusAsync(SqlSugarClient db,long organizationId,List<Menu> menus)
    {
        var definitions=CreateMenus(organizationId).ToList();
        var ids=definitions.Where(x=>x.Code is "personal" or "games").Select(x=>x.Id).ToHashSet();
        var previous=-1;
        while(previous!=ids.Count){previous=ids.Count;foreach(var row in definitions.Where(x=>x.ParentId!=null && ids.Contains(x.ParentId.Value)))ids.Add(row.Id);}
        var pending=definitions.Where(x=>ids.Contains(x.Id)&&menus.All(m=>m.Code!=x.Code)).ToList();
        while(pending.Count>0)
        {
            var added=false;
            foreach(var row in pending.ToArray())
            {
                var parentCode=row.ParentId is long parentId?definitions.First(x=>x.Id==parentId).Code:null;
                var parent=parentCode==null?null:menus.FirstOrDefault(x=>x.Code==parentCode&&!x.IsDeleted);
                if(parentCode!=null&&parent==null)continue;
                row.ParentId=parent?.Id;await db.Insertable(row).ExecuteCommandAsync();menus.Add(row);pending.Remove(row);added=true;
            }
            if(!added)break;
        }
    }
    /// <summary>
    /// 拆分共享空间菜单并保留原有读取能力 不恢复删除节点
    /// </summary>
    /// <param name="db">组织事务连接</param>
    /// <param name="organizationId">组织标识</param>
    /// <param name="menus">已有菜单</param>
    /// <returns>同步任务</returns>
    private static async Task SynchronizeCoupleMenusAsync(SqlSugarClient db, long organizationId, List<Menu> menus)
    {
        var source = menus.FirstOrDefault(x => x.Code == "couple" && !x.IsDeleted && x.Kind == "menu");
        var personal = menus.FirstOrDefault(x => x.Code == "personal" && !x.IsDeleted && x.Kind == "directory");
        if (source is null || personal is null) return;
        var group = menus.FirstOrDefault(x => x.Code == "couple-group");
        if (group is null)
        {
            group = new Menu { Code = "couple-group", Name = "共享空间", Kind = "directory", ParentId = personal.Id, OrganizationId = organizationId };
            await db.Insertable(group).ExecuteCommandAsync(); menus.Add(group);
        }
        if (group.IsDeleted || group.Kind != "directory") return;
        var original = source.ParentId == personal.Id;
        if (original)
        {
            source.ParentId = group.Id;
            if (source.Name is "共享空间" or "情侣空间") source.Name = "空间概览";
            await db.Updateable(source).ExecuteCommandAsync();
        }
        var grants = source.Enabled && source.PermissionCode == "couple:read"
            ? await db.Queryable<RoleMenu>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId && x.MenuId == source.Id).ToListAsync() : new List<RoleMenu>();
        foreach (var definition in CreateMenus(organizationId).Where(x => x.Kind == "menu" && x.Code.StartsWith("couple-")))
        {
            if (menus.Any(x => x.Code == definition.Code)) continue;
            definition.ParentId = group.Id; definition.Enabled = source.Enabled;
            await db.Insertable(definition).ExecuteCommandAsync(); menus.Add(definition);
            foreach (var grant in grants)
                await db.Insertable(new RoleMenu { OrganizationId = organizationId, RoleId = grant.RoleId, MenuId = definition.Id }).ExecuteCommandAsync();
        }
    }

    /// <summary>
    /// 按原有便签能力拆分目录与便签本授权 历史读取为新能力不自动授予
    /// </summary>
    /// <param name="db">当前组织事务连接</param>
    /// <param name="organizationId">组织标识</param>
    /// <param name="menus">已有菜单节点</param>
    /// <returns>迁移任务</returns>
    private static async Task SynchronizeNoteMenusAsync(SqlSugarClient db, long organizationId, List<Menu> menus)
    {
        var oldPage = menus.FirstOrDefault(x => x.Code == "notes");
        if (oldPage?.IsDeleted == true) return;
        var definitions = CreateMenus(organizationId).Where(x => x.Code == "notes-group" || x.Code == "notebooks"
            || x.Code.StartsWith("notebooks:", StringComparison.Ordinal) || x.Code == "note-history" || x.Code == "notes:move");
        foreach (var definition in definitions)
        {
            if (menus.Any(x => x.Code == definition.Code)) continue;
            var parentCode = definition.Code == "notes-group" ? "personal"
                : definition.Code.Contains(':') ? definition.Code.Split(':')[0] : "notes-group";
            var parent = menus.FirstOrDefault(x => x.Code == parentCode && !x.IsDeleted);
            if (parent == null) continue;
            definition.ParentId = parent.Id;
            await db.Insertable(definition).ExecuteCommandAsync();
            menus.Add(definition);
            // 仅在首次新增等价能力节点时迁移已有有效授权 不重复恢复撤销的授权
            if (oldPage is not { Enabled: true } || definition.Code is "notes-group" or "note-history") continue;
            var sourceCode = definition.Code == "notebooks" ? "notes" : definition.Code == "notes:move" ? "notes:update"
                : "notes:" + definition.Code.Split(':')[1];
            var source = menus.FirstOrDefault(x => x.Code == sourceCode && !x.IsDeleted && x.Enabled);
            if (source == null || source.PermissionCode != (sourceCode == "notes" ? "notes:read" : sourceCode)) continue;
            var grants = await db.Queryable<RoleMenu>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId && x.MenuId == source.Id).ToListAsync();
            foreach (var grant in grants)
                await db.Insertable(new RoleMenu { OrganizationId = organizationId, RoleId = grant.RoleId, MenuId = definition.Id }).ExecuteCommandAsync();
        }
        var group = menus.FirstOrDefault(x => x.Code == "notes-group" && !x.IsDeleted);
        if (oldPage != null && group != null && (oldPage.ParentId != group.Id || oldPage.Name == "每日便签" || oldPage.Path != PagePath("notes") || oldPage.Sort != 1))
        {
            var name = oldPage.Name == "每日便签" ? "全部便签" : oldPage.Name;
            await db.Updateable<Menu>().SetColumns(x => new Menu { ParentId = group.Id, Name = name, Path = PagePath("notes"), Sort = 1, UpdatedAt = DateTime.UtcNow })
                .Where(x => x.Id == oldPage.Id && x.OrganizationId == organizationId && !x.IsDeleted).ExecuteCommandAsync();
        }
    }

    /// <summary>
    /// 按旧单页已有能力迁移子页面授权 不恢复已删除节点
    /// </summary>
    /// <param name="db">组织事务连接</param>
    /// <param name="organizationId">组织标识</param>
    /// <param name="menus">已有菜单</param>
    /// <returns>迁移任务</returns>
    private static async Task SynchronizeAccountingMenusAsync(SqlSugarClient db, long organizationId, List<Menu> menus)
    {
        var oldPage = menus.FirstOrDefault(x => x.Code == "accounting");
        if (oldPage?.IsDeleted == true) return;
        // 先确保个人空间存在 再依次创建记账目录及页面和按钮
        foreach (var definition in CreateMenus(organizationId).Where(x => x.Code == "personal" || x.Code == "accounting-group" || x.Code.StartsWith("accounting-", StringComparison.Ordinal)))
        {
            if (menus.Any(x => x.Code == definition.Code)) continue;
            var parentCode = definition.Code == "personal" ? null : definition.Code == "accounting-group" ? "personal" : definition.Code.Contains(':') ? definition.Code.Split(':')[0] : "accounting-group";
            var parent = parentCode is null ? null : menus.FirstOrDefault(x => x.Code == parentCode && !x.IsDeleted);
            if (parentCode is not null && parent is null) continue;
            definition.ParentId = parent?.Id; await db.Insertable(definition).ExecuteCommandAsync(); menus.Add(definition);
            if (oldPage is null || !oldPage.Enabled || definition.Code is "personal" or "accounting-group" || (definition.Code.StartsWith("accounting-templates", StringComparison.Ordinal) || definition.Code.StartsWith("accounting-currencies", StringComparison.Ordinal))) continue;
            var action = definition.Code.Contains(':') ? definition.Code.Split(':')[1] : "read";
            var source = action == "read" ? oldPage : menus.FirstOrDefault(x => x.Code == "accounting:" + action && !x.IsDeleted && x.Enabled);
            if (source is null) continue;
            var grants = await db.Queryable<RoleMenu>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId && x.MenuId == source.Id).ToListAsync();
            foreach (var grant in grants)
                if (!await db.Queryable<RoleMenu>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId && x.RoleId == grant.RoleId && x.MenuId == definition.Id).AnyAsync())
                    await db.Insertable(new RoleMenu { OrganizationId = organizationId, RoleId = grant.RoleId, MenuId = definition.Id }).ExecuteCommandAsync();
        }
        // 合并报表页面时迁移原报表读取授权 保留角色授权历史
        var report = menus.FirstOrDefault(x => x.Code == "accounting-reports" && !x.IsDeleted);
        var overview = menus.FirstOrDefault(x => x.Code == "accounting-overview" && !x.IsDeleted && x.Enabled);
        if (report is not null && overview is not null)
        {
            var grants = await db.Queryable<RoleMenu>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId && x.MenuId == report.Id).ToListAsync();
            foreach (var grant in grants)
                if (!await db.Queryable<RoleMenu>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId && x.RoleId == grant.RoleId && x.MenuId == overview.Id).AnyAsync())
                    await db.Insertable(new RoleMenu { OrganizationId = organizationId, RoleId = grant.RoleId, MenuId = overview.Id }).ExecuteCommandAsync();
            await db.Updateable<Menu>().SetColumns(x => new Menu { IsDeleted = true, UpdatedAt = DateTime.UtcNow }).Where(x => x.Id == report.Id && x.OrganizationId == organizationId).ExecuteCommandAsync();
        }
        var group = menus.FirstOrDefault(x => x.Code == "accounting-group" && !x.IsDeleted);
        if (oldPage is not null && group is not null && oldPage.ParentId != group.Id)
            await db.Updateable<Menu>().SetColumns(x => new Menu { ParentId = group.Id, Name = "记账流水", Path = PagePath("accounting"), UpdatedAt = DateTime.UtcNow })
                .Where(x => x.Id == oldPage.Id && x.OrganizationId == organizationId).ExecuteCommandAsync();
    }
}
