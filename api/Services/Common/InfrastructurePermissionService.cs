using API.Entities;
using API.Infrastructure;

namespace API.Services;

/// <summary>
/// 补齐 API 权限按钮 不自动授予普通角色 也不创建未实现的页面路由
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
            await db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(724091832)");
            await InfrastructureDataDefaults.SeedAsync(db, organizationId);
            var existing = await db.Queryable<Menu>().Where(x => x.OrganizationId == organizationId).ToListAsync();
            var configuration = existing.FirstOrDefault(x => x.Code == "configuration-functions");
            if (configuration is null)
            {
                configuration = new Menu { Code = "configuration-functions", Name = "配置与功能", Kind = "directory", OrganizationId = organizationId, Sort = 90 };
                await db.Insertable(configuration).ExecuteCommandAsync();
                existing.Add(configuration);
            }
            var group = existing.FirstOrDefault(x => x.Code == "infrastructure-permissions");
            if (group?.IsDeleted == true) { await db.Ado.CommitTranAsync(); return; }
            if (group is null)
            {
                group = new Menu { Code = "infrastructure-permissions", Name = "基础设施接口权限", Kind = "directory", OrganizationId = organizationId, Sort = 99 };
                await db.Insertable(group).ExecuteCommandAsync();
            }
            foreach (var (code, name) in new (string, string)[]
            {
                ("system-config:read", "读取系统配置"), ("system-config:update", "维护系统配置"), ("system-config:delete", "删除系统配置"),
                ("language-resources:read", "读取语言资源"), ("language-resources:update", "维护语言资源"), ("language-resources:delete", "删除语言覆盖"),
                ("security-policy:read", "读取账号安全策略"), ("security-policy:update", "维护账号安全策略"),
                ("dictionary:read", "读取字典"), ("dictionary:update", "维护字典"), ("dictionary:delete", "删除字典"),
                ("sequence:next", "生成流水号"), ("files:read", "下载文件"), ("files:create", "上传文件"), ("files:delete", "删除文件"),
                ("notifications:send", "发送站内通知"), ("email:send", "发送邮件"), ("webhook:send", "发送 Webhook"),
                ("audit-logs:read", "读取业务审计"), ("exception-logs:read", "读取异常日志"),
                ("scheduled-jobs:read", "读取定时任务"), ("scheduled-jobs:trigger", "触发定时任务"),
                ("mail:read", "读取邮件"), ("mail:configure", "配置邮件"), ("mail:write", "维护邮件草稿"), ("mail:send", "发送邮件"),
                ("redis:read", "读取Redis配置"), ("redis:configure", "配置Redis"), ("redis:test", "测试Redis"),
                ("scheduled-jobs:update", "维护定时任务"), ("scheduled-jobs:delete", "删除定时任务"), ("job-logs:read", "查询任务运行日志")
            })
                if (existing.All(x => x.Code != code)) await db.Insertable(new Menu { Code = code, Name = name,
                    PermissionCode = code, Kind = "button", ParentId = group.Id, OrganizationId = organizationId }).ExecuteCommandAsync();
            foreach (var (code, name, directory) in new[] { ("mail", "邮件维护", "configuration-functions"), ("redis", "Redis维护", "configuration-functions"),
                ("system-config", "系统配置", "configuration-functions"), ("language-resources", "语言资源维护", "configuration-functions"), ("dictionary", "业务字典", "configuration-functions"),
                ("scheduled-jobs", "定时任务维护", "configuration-functions"), ("job-logs", "任务运行日志", "logs"),
                ("audit-logs", "审计日志", "logs"), ("exception-logs", "异常日志", "logs") })
                if (existing.All(x => x.Code != code)) await db.Insertable(new Menu { Code = code, Name = name, Kind = "menu",
                    Path = "/system/" + code, PermissionCode = code + ":read", OrganizationId = organizationId,
                    ParentId = existing.FirstOrDefault(x => !x.IsDeleted && x.Code == directory)?.Id ?? group.Id }).ExecuteCommandAsync();
            if (!configuration.IsDeleted)
                foreach (var page in existing.Where(x => !x.IsDeleted && new[] { "mail", "redis", "scheduled-jobs" }.Contains(x.Code)))
                    await db.Updateable<Menu>().SetColumns(x => new Menu { ParentId = configuration.Id }).Where(x => x.Id == page.Id).ExecuteCommandAsync();
            // 合并 Redis 页面后停用独立测试菜单 保留测试动作权限
            await db.Updateable<Menu>().SetColumns(x => new Menu { IsDeleted = true })
                .Where(x => x.OrganizationId == organizationId && x.Code == "redis-test" && x.Kind == "menu").ExecuteCommandAsync();
            // 只重命名内置旧标题 保留自定义标题 主键和已有角色授权
            var pageCodes = new[] { "users", "roles", "menus", "organizations", "positions", "departments", "sessions", "organization-members" };
            foreach (var page in existing.Where(x => x.Kind == "menu" && pageCodes.Contains(x.Code) && x.Name.EndsWith("管理")))
                await db.Updateable<Menu>().SetColumns(x => new Menu { Name = page.Name.Substring(0, page.Name.Length - 2) + "维护" })
                    .Where(x => x.Id == page.Id).ExecuteCommandAsync();
            await db.Updateable<Menu>().SetColumns(x => new Menu { IsDeleted = true })
                .Where(x => x.OrganizationId == organizationId && x.Code == "organizations:delete").ExecuteCommandAsync();
            await db.Updateable<Menu>().SetColumns(x => new Menu { Name = "组织成员维护" })
                .Where(x => x.OrganizationId == organizationId && x.Code == "organization-members" && x.Name == "组织成员" && !x.IsDeleted).ExecuteCommandAsync();
            await db.Ado.CommitTranAsync();
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }
}
