using API.Authentication.Repositories;
using API.Authentication.Services;
using API.Common.Repositories;
using API.Common.Services;
using API.Domains.OrganizationManagement.Dtos;
using API.Domains.OrganizationManagement.Entities;
using API.Infrastructure;
using FluentValidation;
using API.Tools.Common;

namespace API.Domains.OrganizationManagement.Services;

/// <summary>
/// 组织成员管理 共享账号与组织部门岗位分离
/// </summary>
/// <param name="repository">组织数据仓储</param>
/// <param name="validator">业务输入验证器</param>
/// <param name="current">当前账号权限服务</param>
/// <param name="unit">组织事务边界</param>
/// <param name="identity">共享身份数据仓储</param>
/// <param name="departments">部门数据仓储</param>
/// <param name="positions">岗位数据仓储</param>
/// <param name="connections">组织数据库连接</param>
/// <param name="dataPermissions">数据范围权限服务</param>
public sealed class OrganizationMemberService(IRepository<OrganizationMember> repository,
    IValidator<OrganizationMemberDto> validator, CurrentUser current, DatabaseUnitOfWork unit,
    IdentityRepository identity, IRepository<Department> departments, IRepository<Position> positions,
    DatabaseConnections connections, DataPermissionService dataPermissions) : BaseService<OrganizationMember, OrganizationMemberDto>(repository, validator, current, unit)
{
    /// <summary>
    /// 成员与部门岗位引用共用组织管理锁
    /// </summary>
    protected override string TransactionLockKey => "management:" + Current.OrganizationId;
    /// <summary>
    /// 写操作必须具备目标组织管理资格
    /// </summary>
    /// <returns>检查任务</returns>
    public async Task RequireManagementAsync()
    {
        if (!Current.IsAdministrator && await Current.MemberAsync() is not { IsOrganizationAdministrator: true })
            throw new BusinessException("没有目标组织的管理资格", HttpStatusCode.Forbidden);
    }
    /// <summary>
    /// 校验共享账号与目标组织引用
    /// </summary>
    /// <param name="entity">成员</param>
    /// <param name="input">输入</param>
    /// <param name="creating">是否新增</param>
    /// <returns>检查任务</returns>
    protected override async Task BeforeSaveAsync(OrganizationMember entity, OrganizationMemberDto input, bool creating)
    {
        await RequireManagementAsync();
        var account = await identity.FindUserAsync(input.UserName.Trim().ToUpperInvariant());
        if (account is not { Enabled: true }) throw new BusinessException("共享账号不存在或已停用");
        var previous = creating ? null : await Repository.GetAsync(entity.Id);
        if (previous is not null && previous.UserId != account.Id) throw new BusinessException("成员账号不可更改");
        entity.UserId = account.Id;
        entity.UserName = account.UserName;
        entity.OrganizationId = Current.OrganizationId;
        // 导入使用业务编码定位当前组织的部门岗位 不接受跨组织标识
        if (input.DepartmentCode is not null)
        {
            var code = input.DepartmentCode.Trim();
            var department = await connections.Tenant.Queryable<Department>().Where(x => !x.IsDeleted && x.Enabled
                && x.OrganizationId == Current.OrganizationId && x.Code == code).FirstAsync();
            if (department is null) throw new BusinessException("部门不存在或已停用");
            entity.DepartmentId = department.Id;
        }
        if (input.PositionCode is not null)
        {
            var code = input.PositionCode.Trim();
            var position = await connections.Tenant.Queryable<Position>().Where(x => !x.IsDeleted && x.Enabled
                && x.OrganizationId == Current.OrganizationId && x.Code == code).FirstAsync();
            if (position is null) throw new BusinessException("岗位不存在或已停用");
            entity.PositionId = position.Id;
        }
        await dataPermissions.EnsureUserTargetAsync(entity, previous);
        if (creating && await connections.Catalog.Queryable<OrganizationMember>().Where(x => x.UserId == account.Id
            && x.OrganizationId == entity.OrganizationId).AnyAsync()) throw new BusinessException("该账号已加入此组织或成员已删除");
        if (entity.DepartmentId is long departmentId && await departments.GetAsync(departmentId) is not { Enabled: true })
            throw new BusinessException("部门不存在或已停用");
        if (entity.PositionId is long positionId && await positions.GetAsync(positionId) is not { Enabled: true })
            throw new BusinessException("岗位不存在或已停用");
        if (entity.UserId == Current.Id && (!entity.Enabled || previous is { IsOrganizationAdministrator: true } && !entity.IsOrganizationAdministrator))
            throw new BusinessException("不能禁用自己或撤销自己的组织管理资格");
        if (!entity.Enabled || previous is not null && previous.IsOrganizationAdministrator != entity.IsOrganizationAdministrator)
            await identity.RevokeOrganizationSessionsAsync(entity.UserId, Current.OrganizationId);
    }
    /// <summary>
    /// 删除成员同时撤销该组织会话 保留其他组织成员关系
    /// </summary>
    /// <param name="entity">成员</param>
    /// <returns>检查任务</returns>
    protected override async Task BeforeDeleteAsync(OrganizationMember entity)
    {
        await RequireManagementAsync();
        if (entity.UserId == Current.Id) throw new BusinessException("不能删除当前登录成员");
        await identity.RevokeOrganizationSessionsAsync(entity.UserId, Current.OrganizationId);
    }
}

/// <summary>
/// 成员字段校验
/// </summary>
public sealed class OrganizationMemberValidator : AbstractValidator<OrganizationMemberDto>
{
    /// <summary>
    /// 使用统一账号长度配置
    /// </summary>
    /// <param name="rules">字段规则</param>
    public OrganizationMemberValidator(ValidationOptions rules)
    {
        RuleFor(x => x.UserName).NotEmpty().MaximumLength(rules.NameMaxLength);
        RuleFor(x => x.DepartmentCode).MaximumLength(rules.CodeMaxLength);
        RuleFor(x => x.PositionCode).MaximumLength(rules.CodeMaxLength);
    }
}
