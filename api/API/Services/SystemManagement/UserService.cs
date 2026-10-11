// 系统用户角色和菜单 业务规则
using API.Common;
using API.Dtos;
using API.Entities;
using API.Repositories;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace API.Services;
/// <summary>
/// 用户管理业务 Identity 密码管理 按动作权限和数据范围操作
/// </summary>
/// <param name="repository">用户仓储</param>
/// <param name="validator">用户验证器</param>
/// <param name="current">当前用户</param>
/// <param name="unit">事务管理</param>
/// <param name="manager">Identity 密码与账号管理</param>
/// <param name="identity">认证仓储</param>
/// <param name="organizations">组织仓储</param>
/// <param name="positions">岗位仓储</param>
public sealed class UserService(IRepository<User> repository, IValidator<UserDto> validator, CurrentUser current,
    DatabaseUnitOfWork unit, UserManager<User> manager, IdentityRepository identity,
    IRepository<Organization> organizations, IRepository<Position> positions) : BaseService<User, UserDto>(repository, validator, current, unit)
{
    /// <summary>
    /// 用户和系统配置共享关联写入锁
    /// </summary>
    protected override string TransactionLockKey => "management:" + Current.OrganizationId;
    #region 用户安全规则
    /// <summary>
    /// 对用户写入获取事务锁 避免密码和登录状态发生竞争
    /// </summary>
    /// <param name="id">主键</param>
    /// <returns>操作结果或完成任务</returns>
    protected override Task BeforeReadForWriteAsync(long id) => Unit.LockAsync("user:" + id);
    /// <summary>
    /// 执行模块保存规则和引用关系检查
    /// </summary>
    /// <param name="entity">业务实体</param>
    /// <param name="input">模块业务入参</param>
    /// <param name="creating">是否新增</param>
    /// <returns>操作结果或完成任务</returns>
    protected override async Task BeforeSaveAsync(User entity, UserDto input, bool creating)
    {
        if (!entity.OrganizationId.HasValue || await organizations.GetAsync(entity.OrganizationId.Value) is not { Enabled: true }) throw new BusinessException("所属组织不存在或已停用");
        if (!Current.IsAdministrator && entity.IsAdministrator) throw new BusinessException("只有管理员可以设置管理员账号", 403);
        var existing = creating ? null : await Repository.GetAsync(entity.Id);
        if ((creating || existing?.PositionId != entity.PositionId || entity.OrganizationId == Current.OrganizationId) && entity.PositionId is long positionId && (await positions.GetAsync(positionId) is not { Enabled: true } position || position.OrganizationId != entity.OrganizationId)) throw new BusinessException("岗位不存在或不属于该组织");
        if (!creating)
        {
            if (input.Password is not null) throw new BusinessException("修改密码请使用独立密码接口");
            var previous = await Repository.GetAsync(entity.Id);
            if (!Current.IsAdministrator && previous!.IsAdministrator) throw new BusinessException("只有管理员可以维护管理员账号", 403);
            if (previous!.OrganizationId != entity.OrganizationId) throw new BusinessException("账号创建后不能转移组织 请重新建立账号");
            if (previous.IsAdministrator != entity.IsAdministrator) await identity.RevokeSessionsAsync(entity.Id);
            if (entity.Id == Current.Id && previous.IsAdministrator != entity.IsAdministrator) throw new BusinessException("不能修改自己的管理员标记");
            if (previous.UserName != entity.UserName) throw new BusinessException("登录账号创建后不可修改");
            if (!entity.Enabled)
            {
                if (entity.Id == Current.Id) throw new BusinessException("不能禁用当前登录账号");
                await identity.RevokeSessionsAsync(entity.Id);
            }
        }
    }
    /// <summary>
    /// 通过 Identity 创建用户并校验密码强度
    /// </summary>
    /// <param name="entity">业务实体</param>
    /// <param name="input">模块业务入参</param>
    /// <returns>操作结果或完成任务</returns>
    protected override async Task PersistCreateAsync(User entity, UserDto input)
    {
        if (string.IsNullOrWhiteSpace(input.Password)) throw new BusinessException("新建用户必须提供初始密码");
        AuthService.ValidatePassword(input.Password, Current.Options);
        AuthService.Ensure(await manager.CreateAsync(entity, input.Password));
    }
    /// <summary>
    /// 执行模块删除保护并软删除关联
    /// </summary>
    /// <param name="entity">业务实体</param>
    /// <returns>操作结果或完成任务</returns>
    protected override async Task BeforeDeleteAsync(User entity)
    {
        if (entity.Id == Current.Id) throw new BusinessException("不能删除当前登录账号");
        if (!Current.IsAdministrator && entity.IsAdministrator) throw new BusinessException("只有管理员可以维护管理员账号", 403);
        await identity.RevokeSessionsAsync(entity.Id);
        // 用户软删除和会话撤销在主库事务内完成 已有角色关联因账号不可用而失效
    }
    /// <summary>
    /// 按按钮权限重置用户密码 撤销该用户全部会话
    /// </summary>
    /// <param name="id">用户主键</param>
    /// <param name="input">新密码</param>
    /// <returns>重置任务</returns>
    public async Task ResetPasswordAsync(long id, PasswordDto input)
    {
        await Current.RequireAsync("users:reset-password");
        AuthService.ValidatePassword(input.Password, Current.Options);
        await Unit.ExecuteAsync(async () =>
        {
            await BeforeReadForWriteAsync(id);
            var user = await FindAsync(id);
            if (!Current.IsAdministrator && user.IsAdministrator) throw new BusinessException("只有管理员可以重置管理员密码", 403);
            var token = await manager.GeneratePasswordResetTokenAsync(user);
            AuthService.Ensure(await manager.ResetPasswordAsync(user, token, input.Password));
            user.AccessFailedCount = 0; user.LockoutEnd = null;
            await Repository.UpdateAsync(user);
            await identity.RevokeSessionsAsync(id);
            return true;
        }, "management", catalog: true);
    }
    #endregion
}
