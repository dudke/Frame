// 页面路由 /system/menus
using API.Authentication.Services;
using API.Common.Repositories;
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Entities;
using API.Domains.SystemManagement.Repositories;
using API.Tools.Common;

namespace API.Domains.SystemManagement.Services;

/// <summary>
/// 导航内部访问记录 复用已有菜单授权 不增加独立维护权限
/// </summary>
/// <param name="current">当前账号及菜单权限</param>
/// <param name="repository">访问统计仓储</param>
/// <param name="unit">组织事务</param>
public sealed class MenuVisitService(CurrentUser current, MenuVisitRepository repository, DatabaseUnitOfWork unit)
{
    /// <summary>
    /// 验证菜单确实属于当前授权导航 后端累计访问次数
    /// </summary>
    /// <param name="input">实际进入页面的菜单编码</param>
    /// <returns>记录任务</returns>
    public async Task RecordAsync(MenuVisitInput input)
    {
        if (input.VisitId == Guid.Empty || string.IsNullOrWhiteSpace(input.MenuCode) || input.MenuCode.Length > 100) throw new BusinessException("菜单编码无效");
        var menu = (await AccessibleMenusAsync()).FirstOrDefault(x => x.Code == input.MenuCode)
            ?? throw new BusinessException("菜单不存在或无权访问", HttpStatusCode.Forbidden);
        await unit.ExecuteAsync(async () =>
        {
            await repository.RecordAsync(menu.Id, current.Id, current.OrganizationId);
            return true;
        }, $"menu-visit:{current.OrganizationId}:{current.Id}:{menu.Id}");
    }
    /// <summary>
    /// 返回本人最近访问的有效菜单 不返回其他用户统计
    /// </summary>
    /// <returns>最近访问菜单</returns>
    public async Task<MenuVisitDto[]> RecentAsync()
    {
        var menus = (await AccessibleMenusAsync()).ToDictionary(x => x.Id);
        var visits = await repository.RecentAsync(current.Id, current.OrganizationId, menus.Keys.ToArray());
        return visits.Select(x => new MenuVisitDto(menus[x.MenuId].Code, menus[x.MenuId].Name, menus[x.MenuId].Path, x.VisitCount, x.LastVisitedAt)).ToArray();
    }
    /// <summary>
    /// 菜单必须仍为有效导航且当前账号仍具备其业务读取权限
    /// </summary>
    /// <returns>本次请求可访问的菜单</returns>
    private async Task<Menu[]> AccessibleMenusAsync()
    {
        var result = new List<Menu>();
        foreach (var menu in (await current.MenusAsync()).Where(x => x.Kind == "menu" && x.Enabled && !x.IsDeleted
            && x.Path.StartsWith('/') && !x.Path.StartsWith("//", StringComparison.Ordinal)))
            if (await current.CanAsync(menu.PermissionCode.Length > 0 ? menu.PermissionCode : menu.Code + ":read")) result.Add(menu);
        return result.ToArray();
    }
}

