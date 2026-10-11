// 公共基础复用 业务规则
using API.Dtos;
using API.Entities;
using API.Repositories;
namespace API.Services;
/// <summary>
/// 初始账号和菜单定义 不覆盖已有密码
/// </summary>
/// <param name="identity">账号目录</param>
/// <param name="provisioning">组织初始化业务</param>
/// <param name="configuration">初次启动配置</param>
public sealed class DatabaseSeeder(IdentityRepository identity, OrganizationProvisioningService provisioning, IConfiguration configuration)
{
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
        foreach (var (code, name) in new[] { ("system", "系统管理"), ("organization", "组织架构"), ("logs", "日志审计") })
        {
            var directory = new Menu { Name = name, Code = code, Kind = "directory", OrganizationId = organizationId, Sort = groups.Count };
            result.Add(directory);
            groups[code] = directory;
        }
        foreach (var (code, name, group) in new[] { ("users", "用户管理", "system"), ("roles", "角色管理", "system"), ("menus", "菜单管理", "system"), ("code-generator", "代码生成器", "system"),
            ("organizations", "组织管理", "organization"), ("positions", "岗位管理", "organization"), ("login-logs", "登录日志", "logs"), ("operation-logs", "操作审计", "logs") })
        {
            var page = new Menu { Name = name, Code = code, Kind = "menu", ParentId = groups[group].Id, Path = "/system/" + code,
                PermissionCode = code + ":read", OrganizationId = organizationId };
            result.Add(page);
            if (group == "logs") continue;
            if (code == "code-generator") { result.Add(new Menu { Name = "生成代码", Code = code + ":create", PermissionCode = code + ":create", Kind = "button", ParentId = page.Id, OrganizationId = organizationId }); continue; }
            var actions = new List<(string, string)> { ("create", "新增"), ("update", "修改"), ("delete", "删除"), ("import", "导入"), ("export", "导出") };
            if (code == "organizations") actions.RemoveAll(x => x.Item1 == "import");
            if (code == "users") actions.AddRange([("reset-password", "重置密码"), ("assign-roles", "分配角色")]);
            if (code == "roles") actions.Add(("assign-menus", "分配菜单"));
            foreach (var (action, label) in actions) result.Add(new Menu { Name = label, Code = code + ":" + action,
                PermissionCode = code + ":" + action, Kind = "button", ParentId = page.Id, OrganizationId = organizationId });
        }
        return result;
    }
}
