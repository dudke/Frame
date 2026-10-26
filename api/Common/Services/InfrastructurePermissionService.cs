using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;

namespace API.Common.Services;

/// <summary>
/// 按已实现功能组织授权节点 迁移旧技术节点且不自动扩权
/// </summary>
/// <param name="factory">数据库连接工厂</param>
public sealed class InfrastructurePermissionService(DatabaseFactory factory)
{
    /// <summary>
    /// 为已就绪组织补齐基础设施菜单和动作权限
    /// </summary>
    /// <returns>异步操作完成任务</returns>
    public async Task SeedAsync()
    {
        using var catalog = factory.Create(factory.CatalogName);
        var organizations = await catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.IsReady).ToListAsync();
        foreach (var org in organizations)
        {
            using var db = factory.Create(org.DatabaseName);
            await SeedOrganizationAsync(db, org.Id);
        }
    }

    /// <summary>
    /// 幂等写入单个组织的基础设施菜单及权限定义
    /// </summary>
    /// <param name="db">目标组织数据库连接</param>
    /// <param name="organizationId">所属组织标识</param>
    /// <returns>异步操作完成任务</returns>
    public static async Task SeedOrganizationAsync(SqlSugar.SqlSugarClient db, long organizationId)
    {
        await db.Ado.BeginTranAsync();
        try
        {
            await DatabaseFactory.LockSchemaAsync(db);
            await InfrastructureDataDefaults.SeedAsync(db, organizationId);
            var existing = await db.Queryable<Menu>().Where(x => x.OrganizationId == organizationId).ToListAsync();
            var configuration = existing.FirstOrDefault(x => x.Code == "configuration-functions");
            if (configuration is null)
            {
                configuration = new Menu { Code = "configuration-functions", Name = "配置与功能", Kind = "directory", OrganizationId = organizationId, Sort = 90 };
                await db.Insertable(configuration).ExecuteCommandAsync();
                existing.Add(configuration);
            }
            var group = existing.FirstOrDefault(x => x.Code == "notification-center");
            if (group is null)
            {
                group = new Menu { Code = "notification-center", Name = "通知中心", Kind = "directory", ParentId = configuration.Id, OrganizationId = organizationId, Sort = 99 };
                await db.Insertable(group).ExecuteCommandAsync();
                existing.Add(group);
            }
            foreach (var (code, name) in new (string, string)[]
            {
                ("system-config:read", "读取系统配置"), ("system-config:update", "维护系统配置"), ("system-config:delete", "删除系统配置"),
                ("language-resources:read", "读取语言资源"), ("language-resources:update", "维护语言资源"), ("language-resources:delete", "删除语言覆盖"),
                ("organization-applications:review", "审核组织申请"), ("service-files:download", "下载服务文件"), ("dictionary:read", "读取字典"), ("dictionary:update", "维护字典"), ("dictionary:delete", "删除字典"),
                ("notifications:send", "发送站内通知"),
                ("audit-logs:read", "读取业务审计"), ("exception-logs:read", "读取异常日志"),
                ("scheduled-jobs:read", "读取定时任务"), ("scheduled-jobs:trigger", "触发定时任务"),
                ("mail:read", "读取邮件"), ("mail:configure", "配置邮件"), ("mail:write", "维护邮件草稿"), ("mail:send", "发送邮件"),
                ("rabbitmq:read", "读取消息队列"), ("rabbitmq:configure", "维护消息队列"), ("rabbitmq:test", "测试消息队列"), ("rabbitmq:publish", "发送诊断消息"), ("rabbitmq:consume", "读取诊断消息"), ("exception-logs:acknowledge", "确认异常告警"),
                ("redis:read", "读取Redis配置"), ("redis:configure", "配置Redis"), ("redis:test", "测试Redis"),
                ("scheduled-jobs:update", "维护定时任务"), ("scheduled-jobs:delete", "删除定时任务"), ("job-logs:read", "查询任务运行日志")
            })
                if (!code.EndsWith(":read", StringComparison.Ordinal) && existing.All(x => x.Code != code))
                {
                    var button = new Menu { Code = code, Name = name, PermissionCode = code, Kind = "button", ParentId = group.Id, OrganizationId = organizationId };
                    await db.Insertable(button).ExecuteCommandAsync();
                    existing.Add(button);
                }
            foreach (var (code, name, directory) in new[] { ("mail", "邮件维护", "configuration-functions"), ("redis", "Redis维护", "configuration-functions"), ("rabbitmq", "RabbitMQ维护", "configuration-functions"),
                ("organization-applications", "组织申请记录", "platform"), ("service-files", "服务文件维护", "configuration-functions"), ("system-config", "系统配置", "configuration-functions"), ("language-resources", "语言资源维护", "configuration-functions"), ("dictionary", "业务字典", "configuration-functions"),
                ("scheduled-jobs", "定时任务维护", "configuration-functions"), ("job-logs", "任务运行日志", "logs"),
                ("audit-logs", "审计日志", "logs"), ("exception-logs", "异常日志", "logs") })
                if (existing.All(x => x.Code != code))
                {
                    var page = new Menu { Code = code, Name = name, Kind = "menu",
                    Path = DatabaseSeeder.PagePath(code), Component = DatabaseSeeder.PageComponent(DatabaseSeeder.PagePath(code)), PermissionCode = code + ":read", OrganizationId = organizationId,
                    ParentId = existing.FirstOrDefault(x => !x.IsDeleted && x.Code == directory)?.Id ?? configuration.Id };
                    await db.Insertable(page).ExecuteCommandAsync();
                    existing.Add(page);
                }
            // 动作归属实际功能 页面读取节点合并到页面 保留既有角色授权
            foreach (var button in existing.Where(x => !x.IsDeleted && x.Kind == "button" && x.PermissionCode.Contains(':')))
            {
                var resource = button.PermissionCode.Split(':')[0];
                var parent = resource == "notifications" ? group : existing.FirstOrDefault(x => !x.IsDeleted && x.Kind == "menu" && x.Code == resource);
                if (parent is null) continue;
                if (button.PermissionCode == parent.PermissionCode)
                {
                    await db.Updateable<RoleMenu>().SetColumns(x => new RoleMenu { MenuId = parent.Id })
                        .Where(x => x.OrganizationId == organizationId && x.MenuId == button.Id).ExecuteCommandAsync();
                    await db.Updateable<Menu>().SetColumns(x => new Menu { IsDeleted = true }).Where(x => x.Id == button.Id).ExecuteCommandAsync();
                }
                else if (button.ParentId != parent.Id)
                    await db.Updateable<Menu>().SetColumns(x => new Menu { ParentId = parent.Id }).Where(x => x.Id == button.Id).ExecuteCommandAsync();
            }
            var retired = new[] { "infrastructure-permissions", "sequence:next", "files:read", "files:create", "files:delete", "email:send", "webhook:send", "security-policy:read", "security-policy:update" };
            await db.Updateable<Menu>().SetColumns(x => new Menu { IsDeleted = true })
                .Where(x => x.OrganizationId == organizationId && retired.Contains(x.Code)).ExecuteCommandAsync();
            if (!configuration.IsDeleted)
                foreach (var page in existing.Where(x => !x.IsDeleted && new[] { "mail", "redis", "rabbitmq", "scheduled-jobs" }.Contains(x.Code)))
                    await db.Updateable<Menu>().SetColumns(x => new Menu { ParentId = configuration.Id }).Where(x => x.Id == page.Id).ExecuteCommandAsync();
            // 合并 Redis 页面后停用独立测试菜单 保留测试动作权限
            await db.Updateable<Menu>().SetColumns(x => new Menu { IsDeleted = true })
                .Where(x => x.OrganizationId == organizationId && x.Code == "redis-test" && x.Kind == "menu").ExecuteCommandAsync();
            // 只重命名内置旧标题 保留自定义标题 主键和已有角色授权
            var pageCodes = new[] { "users", "roles", "menus", "organizations", "positions", "departments", "sessions" };
            foreach (var page in existing.Where(x => x.Kind == "menu" && pageCodes.Contains(x.Code) && x.Name.EndsWith("管理")))
                await db.Updateable<Menu>().SetColumns(x => new Menu { Name = page.Name.Substring(0, page.Name.Length - 2) + "维护" })
                    .Where(x => x.Id == page.Id).ExecuteCommandAsync();
            await db.Updateable<Menu>().SetColumns(x => new Menu { IsDeleted = true })
                .Where(x => x.OrganizationId == organizationId && x.Code == "organizations:delete").ExecuteCommandAsync();
            foreach (var page in existing.Where(x => !x.IsDeleted && x.Kind == "menu" && new[] { "mail", "redis", "rabbitmq", "scheduled-jobs", "system-config", "language-resources", "dictionary", "job-logs", "audit-logs", "exception-logs" }.Contains(x.Code)))
            {
                var route = DatabaseSeeder.PagePath(page.Code);
                var component = DatabaseSeeder.PageComponent(route);
                if (page.Path != route || page.Component != component)
                    await db.Updateable<Menu>().SetColumns(x => new Menu { Path = route, Component = component }).Where(x => x.Id == page.Id).ExecuteCommandAsync();
            }
            await db.Ado.CommitTranAsync();
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }
}
