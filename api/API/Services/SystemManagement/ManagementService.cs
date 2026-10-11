// 系统用户角色和菜单 业务规则
using API.Common;
using API.Dtos;
using API.Entities;
using API.Repositories;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace API.Services;
/// <summary>
/// 系统管理公共业务规则 组织树检查和被引用对象保护
/// </summary>
/// <typeparam name="TEntity">实体</typeparam>
/// <typeparam name="TDto">DTO</typeparam>
/// <param name="repository">模块仓储</param>
/// <param name="validator">模块验证器</param>
/// <param name="current">当前用户</param>
/// <param name="unit">事务边界</param>
/// <param name="provider">业务仓储获取器</param>
public class ManagementService<TEntity, TDto>(IRepository<TEntity> repository, IValidator<TDto> validator,
    CurrentUser current, DatabaseUnitOfWork unit, IServiceProvider provider) : BaseService<TEntity, TDto>(repository, validator, current, unit)
    where TEntity : BaseEntity, new() where TDto : BaseDto, new()
{
    /// <summary>
    /// 系统配置存在跨模块引用 使用共同锁保证引用检查与写入一致
    /// </summary>
    protected override string TransactionLockKey => "management:" + Current.OrganizationId;
    #region 管理模块规则
    /// <summary>
    /// 执行模块保存规则和引用关系检查
    /// </summary>
    /// <param name="entity">业务实体</param>
    /// <param name="input">模块业务入参</param>
    /// <param name="creating">是否新增</param>
    /// <returns>操作结果或完成任务</returns>
    protected override async Task BeforeSaveAsync(TEntity entity, TDto input, bool creating)
    {
        if (entity is Organization organization)
        {
            if (!Current.IsAdministrator) throw new BusinessException("只有管理员可以维护组织", 403);
            if (creating) throw new BusinessException("请通过组织初始化接口创建数据库");
            var previous = await provider.GetRequiredService<IRepository<Organization>>().GetAsync(organization.Id) ?? throw new BusinessException("组织不存在");
            if (organization.Code != previous.Code) throw new BusinessException("组织编码决定数据库名称 创建后不能修改");
            organization.DatabaseName = previous.DatabaseName;
            organization.IsReady = previous.IsReady;
            organization.OrganizationId = organization.Id;
            if (organization.Id == Current.OrganizationId && !organization.Enabled) throw new BusinessException("不能停用当前登录组织");
            await CheckTreeAsync(organization.Id, organization.ParentId, provider.GetRequiredService<IRepository<Organization>>(), x => x.ParentId);
        }
        if (entity is Menu menu)
        {
            var menus = provider.GetRequiredService<IRepository<Menu>>();
            await CheckTreeAsync(menu.Id, menu.ParentId, menus, x => x.ParentId);
            if (menu.ParentId is long parentId)
            {
                var parent = await menus.GetAsync(parentId);
                if (parent!.OrganizationId != menu.OrganizationId || parent.Kind == "button") throw new BusinessException("上级菜单必须属于同一组织且不能是按钮");
            }
            if (menu.Kind == "button" && string.IsNullOrWhiteSpace(menu.PermissionCode)) throw new BusinessException("按钮必须填写权限编码");
        }
    }
    /// <summary>
    /// 执行模块删除保护并软删除关联
    /// </summary>
    /// <param name="entity">业务实体</param>
    /// <returns>操作结果或完成任务</returns>
    protected override async Task BeforeDeleteAsync(TEntity entity)
    {
        var id = entity.Id;
        if (entity is Role && await provider.GetRequiredService<AuthorizationRepository>().RoleInUseAsync(id)) throw new BusinessException("角色仍被用户使用 请先解除关联");
        if (entity is Role)
        {
            var identity = provider.GetRequiredService<AuthorizationRepository>();
            await identity.SetRoleMenusAsync(id, [], entity.OrganizationId);
        }
        if (entity is Organization)
        {
            if (!Current.IsAdministrator) throw new BusinessException("只有管理员可以维护组织", 403);
            if (id == Current.OrganizationId) throw new BusinessException("不能删除当前登录组织");
            if (await provider.GetRequiredService<IRepository<Organization>>().AnyAsync(x => x.ParentId == id)
                || await provider.GetRequiredService<IRepository<User>>().AnyAsync(x => x.OrganizationId == id)
)
                throw new BusinessException("组织仍有子组织或用户");
        }
        if (entity is Position && await provider.GetRequiredService<IRepository<User>>().AnyAsync(x => x.PositionId == id)) throw new BusinessException("岗位仍被用户使用");
        if (entity is Menu && (await provider.GetRequiredService<IRepository<Menu>>().AnyAsync(x => x.ParentId == id)
            || await provider.GetRequiredService<IRepository<RoleMenu>>().AnyAsync(x => x.MenuId == id))) throw new BusinessException("菜单仍有子菜单或角色关联");

    }
    /// <summary>
    /// 检查上级存在且不产生循环
    /// </summary>
    /// <typeparam name="TTree">树实体</typeparam>
    /// <param name="id">当前对象</param>
    /// <param name="parentId">目标上级</param>
    /// <param name="repository">树仓储</param>
    /// <param name="parent">上级读取委托</param>
    /// <returns>检查任务</returns>
    private static async Task CheckTreeAsync<TTree>(long id, long? parentId, IRepository<TTree> repository, Func<TTree, long?> parent) where TTree : BaseEntity, new()
    {
        var seen = new HashSet<long> { id };
        while (parentId.HasValue)
        {
            if (!seen.Add(parentId.Value)) throw new BusinessException("上级关系不能形成循环");
            var row = await repository.GetAsync(parentId.Value) ?? throw new BusinessException("上级对象不存在");
            parentId = parent(row);
        }
    }
    #endregion
}
