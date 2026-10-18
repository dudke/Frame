using API.Authentication.Services;
using API.Common.Entities;
using API.Common.Repositories;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using API.Domains.SystemManagement.Repositories;
// 系统用户角色和菜单 业务规则
using API.Tools.Common;
namespace API.Domains.SystemManagement.Services;
/// <summary>
/// 维护用户角色和角色菜单 唯一授权来源是菜单按钮节点
/// </summary>
/// <param name="roles">角色仓储</param>
/// <param name="menus">菜单仓储</param>
/// <param name="identity">关联仓储</param>
/// <param name="current">当前身份</param>
/// <param name="unit">事务边界</param>
/// <param name="dataPermissions">授权范围校验</param>
/// <param name="members">目标组织成员与数据范围</param>
public sealed class AuthorizationService(IRepository<Role> roles, IRepository<Menu> menus,
    AuthorizationRepository identity, CurrentUser current, DatabaseUnitOfWork unit, DataPermissionService dataPermissions, IRepository<OrganizationMember> members)
{
    /// <summary>
    /// 校验所属对象并获取其组织
    /// </summary>
    /// <param name="kind">关联类别</param>
    /// <param name="id">所属对象</param>
    /// <returns>对象组织</returns>
    private async Task<long> OwnerAsync(string kind, long id)
    {
        await current.RequireAsync(kind == "roles" ? "organization-members:assign-roles" : "roles:assign-menus");
        if (kind == "roles")
        {
            if (!current.IsAdministrator && await current.MemberAsync() is not { IsOrganizationAdministrator: true })
                throw new BusinessException("没有目标组织管理资格", HttpStatusCode.Forbidden);
            if (!await members.AnyAsync(x => x.UserId == id && x.Enabled)) throw new BusinessException("目标成员不存在 已停用或超出数据范围", HttpStatusCode.Forbidden);
            return current.OrganizationId;
        }
        BaseEntity? owner = kind == "menus" ? await roles.GetAsync(id) : null;
        if (owner?.OrganizationId != current.OrganizationId) throw new BusinessException("对象不属于目标组织或无权访问", HttpStatusCode.Forbidden);
        return owner.OrganizationId.Value;
    }
    /// <summary>
    /// 获取当前关联
    /// </summary>
    /// <param name="kind">关联类别</param>
    /// <param name="ownerId">所属对象</param>
    /// <returns>选中标识</returns>
    public async Task<List<long>> GetAsync(string kind, long ownerId)
    {
        await OwnerAsync(kind, ownerId);
        return await identity.RelationIdsAsync(kind, ownerId);
    }
    /// <summary>
    /// 查询同组织可选项 无需附带模块读取权限
    /// </summary>
    /// <param name="kind">关联类别</param>
    /// <param name="ownerId">所属对象</param>
    /// <returns>同组织角色或菜单</returns>
    public async Task<object> OptionsAsync(string kind, long ownerId)
    {
        var org = await OwnerAsync(kind, ownerId);
        if (kind == "roles")
        {
            var rows = await roles.ListAsync(x => x.OrganizationId == org, current.Options.MaxTreeNodes + 1);
            if (rows.Count > current.Options.MaxTreeNodes) throw new BusinessException("角色选项超出配置上限");
            return rows;
        }
        var nodes = await menus.ListAsync(x => x.OrganizationId == org, current.Options.MaxTreeNodes + 1);
        if (nodes.Count > current.Options.MaxTreeNodes) throw new BusinessException("菜单树超出配置上限");
        return nodes;
    }
    /// <summary>
    /// 替换关联 服务端拒绝跨组织节点与重复标识
    /// </summary>
    /// <param name="kind">关联类别</param>
    /// <param name="ownerId">所属对象</param>
    /// <param name="ids">选中节点</param>
    /// <returns>保存任务</returns>
    public async Task SetAsync(string kind, long ownerId, long[] ids)
    {
        if (ids.Length > current.Options.MaxTreeNodes || ids.Any(x => x <= 0) || ids.Distinct().Count() != ids.Length) throw new BusinessException("关联数量超限或包含重复标识");
        await unit.ExecuteAsync(async () =>
        {
            var org = await OwnerAsync(kind, ownerId);
            if (kind == "roles")
            {
                var found = await roles.ListAsync(x => ids.Contains(x.Id) && x.OrganizationId == org && x.Enabled, ids.Length + 1);
                if (found.Count != ids.Length) throw new BusinessException("角色无效或属于其他组织");
                foreach (var role in found)
                    foreach (var menu in await identity.MenusAsync([role.Id]))
                        if (menu.PermissionCode.Length > 0)
                        {
                            await current.RequireAsync(menu.PermissionCode);
                            await dataPermissions.EnsureGrantAsync(menu.PermissionCode.Split(':')[0], role.DataScope);
                        }
                await identity.SetUserRolesAsync(ownerId, ids, org);
            }
            else
            {
                var found = await menus.ListAsync(x => ids.Contains(x.Id) && x.OrganizationId == org, ids.Length + 1);
                if (found.Count != ids.Length) throw new BusinessException("菜单无效或属于其他组织");
                var role = await roles.GetAsync(ownerId) ?? throw new BusinessException("角色不存在");
                foreach (var menu in found)
                    if (menu.PermissionCode.Length > 0)
                    {
                        await current.RequireAsync(menu.PermissionCode);
                        await dataPermissions.EnsureGrantAsync(menu.PermissionCode.Split(':')[0], role.DataScope);
                    }
                await identity.SetRoleMenusAsync(ownerId, ids, org);
            }
            return true;
        }, "management:" + current.OrganizationId);
    }
}
