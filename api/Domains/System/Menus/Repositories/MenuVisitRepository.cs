// 页面路由 /system/menus
using API.Common.Repositories;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;

namespace API.Domains.SystemManagement.Repositories;

/// <summary>
/// 菜单访问持久化 所有查询固定本人和组织范围
/// </summary>
/// <param name="connections">目标组织连接</param>
public sealed class MenuVisitRepository(DatabaseConnections connections)
{
    /// <summary>
    /// 在调用方事务锁内增加访问次数 不恢复已软删除的记录
    /// </summary>
    /// <param name="menuId">已授权菜单</param>
    /// <param name="userId">当前账号</param>
    /// <param name="organizationId">当前组织</param>
    /// <returns>记录任务</returns>
    public async Task RecordAsync(long menuId, long userId, long organizationId)
    {
        var db = connections.Tenant;
        var row = await db.Queryable<MenuVisit>().Where(x => x.MenuId == menuId && x.UserId == userId && x.OrganizationId == organizationId).FirstAsync();
        if (row is { IsDeleted: true }) return;
        var now = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);
        if (row is null)
            await db.Insertable(new MenuVisit { MenuId = menuId, UserId = userId, OrganizationId = organizationId,
                VisitCount = 1, LastVisitedAt = now, CreatedByUserId = userId }).ExecuteCommandAsync();
        else
            await db.Updateable<MenuVisit>().SetColumns(x => new MenuVisit { VisitCount = x.VisitCount + 1,
                LastVisitedAt = now, UpdatedAt = now, UpdateByUserId = userId })
                .Where(x => x.Id == row.Id && !x.IsDeleted && x.UserId == userId && x.OrganizationId == organizationId).ExecuteCommandAsync();
    }
    /// <summary>
    /// 只读取当前仍有权限且访问次数最多的六个菜单
    /// </summary>
    /// <param name="userId">当前账号</param>
    /// <param name="organizationId">当前组织</param>
    /// <param name="menuIds">当前已授权菜单</param>
    /// <returns>最近访问记录</returns>
    public async Task<List<MenuVisit>> RecentAsync(long userId, long organizationId, long[] menuIds)
    {
        if (menuIds.Length == 0) return [];
        var rows = await connections.Tenant.Queryable<MenuVisit>().Where(x => !x.IsDeleted && x.UserId == userId
            && x.OrganizationId == organizationId && menuIds.Contains(x.MenuId))
            .OrderByDescending(x => x.VisitCount).OrderByDescending(x => x.LastVisitedAt).OrderByDescending(x => x.Id).Take(6).ToListAsync();
        foreach (var row in rows) BaseRepository<MenuVisit>.NormalizeUtc(row);
        return rows;
    }
}
