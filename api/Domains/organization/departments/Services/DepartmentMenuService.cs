// 页面路由 /organization/departments
using API.Common.Services;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using SqlSugar;

namespace API.Domains.OrganizationManagement.Services;

/// <summary>
/// 为已初始化组织补充部门 成员与会话入口 只新增缺失菜单
/// </summary>
/// <param name="factory">数据库边界</param>
public sealed class DepartmentMenuService(DatabaseFactory factory)
{
    /// <summary>
    /// 初始化新增管理菜单及动作 已有普通角色仍由管理员明确授权
    /// </summary>
    /// <returns>初始化任务</returns>
    public async Task SeedAsync()
    {
        using var catalog = factory.Create(factory.CatalogName);
        var organizations = await catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.IsReady).ToListAsync();
        foreach (var organization in organizations)
        {
            using var db = factory.Create(organization.DatabaseName);
            await db.Ado.BeginTranAsync();
            try
            {
                await DatabaseFactory.LockSchemaAsync(db);
                foreach (var resource in new[] { "departments", "users", "sessions" })
                {
                    var groupCode = resource is "users" or "sessions" ? "system" : "organization";
                    var group = await db.Queryable<Menu>().Where(x => !x.IsDeleted && x.OrganizationId == organization.Id && x.Code == groupCode).FirstAsync();
                    if (group is null) continue;
                    var existing = await db.Queryable<Menu>().Where(x => x.OrganizationId == organization.Id
                        && (x.Code == resource || x.Code.StartsWith(resource + ":"))).ToListAsync();
                    // 已删除的入口不自动恢复 编码仍然保留 已有角色不自动扩权
                    if (existing.Any(x => x.Code == resource && x.IsDeleted)) continue;
                    var definitions = DatabaseSeeder.CreateMenus(organization.Id).Where(x => x.Code == resource || x.Code.StartsWith(resource + ":")).ToList();
                    var page = existing.FirstOrDefault(x => x.Code == resource) ?? definitions.Single(x => x.Code == resource);
                    var additions = definitions.Where(x => existing.All(old => old.Code != x.Code)).ToList();
                    foreach (var menu in additions) menu.ParentId = menu.Code == resource ? group.Id : page.Id;
                    if (additions.Count > 0) await db.Insertable(additions).ExecuteCommandAsync();
                }
                await db.Ado.CommitTranAsync();
            }
            catch { await db.Ado.RollbackTranAsync(); throw; }
        }
    }
}
