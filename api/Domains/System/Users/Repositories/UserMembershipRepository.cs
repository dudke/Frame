// 页面路由 /system/users
using API.Domains.OrganizationManagement.Entities;
using API.Infrastructure;
using API.Domains.Platform.Entities;
using SqlSugar;

namespace API.Domains.SystemManagement.Repositories;

/// <summary>
/// 用户组织关系只在主库维护 不向客户端暴露其他组织资料
/// </summary>
/// <param name="connections">主库与目标组织连接</param>
public sealed class UserMembershipRepository(DatabaseConnections connections)
{
    /// <summary>
    /// 批量读取当前组织成员 包含停用成员用于维护
    /// </summary>
    /// <param name="userIds">已通过用户数据权限的标识</param>
    /// <param name="organizationId">当前管理组织</param>
    /// <returns>成员集合</returns>
    public Task<List<OrganizationMember>> ReadAsync(long[] userIds, long organizationId) => connections.Catalog.Queryable<OrganizationMember>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organizationId && userIds.Contains(x.UserId)).ToListAsync();
    /// <summary>
    /// 读取当前组织部门岗位编码用于用户列表与导出
    /// </summary>
    /// <param name="departmentIds">已授权成员的部门标识</param>
    /// <param name="positionIds">已授权成员的岗位标识</param>
    /// <param name="organizationId">当前组织</param>
    /// <returns>部门和岗位编码</returns>
    public async Task<(Dictionary<long, string> Departments, Dictionary<long, string> Positions)> ReferenceCodesAsync(long[] departmentIds, long[] positionIds, long organizationId)
    {
        var departments = departmentIds.Length == 0 ? new Dictionary<long, string>() : (await connections.Tenant.Queryable<Department>()
            .Where(x => !x.IsDeleted && x.OrganizationId == organizationId && departmentIds.Contains(x.Id)).Select(x => new { x.Id, x.Code }).ToListAsync()).ToDictionary(x => x.Id, x => x.Code);
        var positions = positionIds.Length == 0 ? new Dictionary<long, string>() : (await connections.Tenant.Queryable<Position>()
            .Where(x => !x.IsDeleted && x.OrganizationId == organizationId && positionIds.Contains(x.Id)).Select(x => new { x.Id, x.Code }).ToListAsync()).ToDictionary(x => x.Id, x => x.Code);
        return (departments, positions);
    }
    /// <summary>
    /// 精确读取组织关系 包含已移出关系用于重新加入
    /// </summary>
    /// <param name="userId">已授权用户</param>
    /// <param name="organizationId">已授权组织</param>
    /// <returns>组织关系</returns>
    public async Task<OrganizationMember?> FindAsync(long userId, long organizationId) => await connections.Catalog.Queryable<OrganizationMember>()
        .Where(x => x.UserId == userId && x.OrganizationId == organizationId).FirstAsync();
    /// <summary>
    /// 判断账号是否仍归属其他未删除组织 停用的组织或成员关系仍然保留
    /// </summary>
    /// <param name="userId">已授权用户</param>
    /// <param name="organizationId">本次删除的组织</param>
    /// <returns>是否存在其他组织归属</returns>
    public Task<bool> HasOtherMembershipAsync(long userId, long organizationId) => connections.Catalog.Queryable<OrganizationMember>()
        .Where(x => !x.IsDeleted && x.UserId == userId && x.OrganizationId != organizationId
            && SqlFunc.Subqueryable<Organization>().Where(o => !o.IsDeleted && o.Id == x.OrganizationId).Any()).AnyAsync();
    /// <summary>
    /// 在调用方主库事务内保存组织关系
    /// </summary>
    /// <param name="member">已校验的组织关系</param>
    /// <param name="creating">是否首次建立</param>
    /// <returns>保存任务</returns>
    public async Task SaveAsync(OrganizationMember member, bool creating)
    {
        if (creating) await connections.Catalog.Insertable(member).ExecuteCommandAsync();
        else await connections.Catalog.Updateable(member).Where(x => x.Id == member.Id).ExecuteCommandAsync();
    }
    /// <summary>
    /// 校验部门与岗位为当前组织的有效引用 支持导入编码
    /// </summary>
    /// <param name="input">组织字段</param>
    /// <param name="organizationId">当前管理组织</param>
    /// <returns>校验任务</returns>
    public async Task ValidateReferencesAsync(API.Domains.SystemManagement.Dtos.UserDto input, long organizationId)
    {
        if (input.DepartmentCode is not null)
        {
            var code = input.DepartmentCode.Trim();
            var row = await connections.Tenant.Queryable<Department>().Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == organizationId && x.Code == code).FirstAsync();
            if (row is null) throw new API.Tools.Common.BusinessException("部门不存在或已停用");
            input.DepartmentId = row.Id;
        }
        if (input.PositionCode is not null)
        {
            var code = input.PositionCode.Trim();
            var row = await connections.Tenant.Queryable<Position>().Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == organizationId && x.Code == code).FirstAsync();
            if (row is null) throw new API.Tools.Common.BusinessException("岗位不存在或已停用");
            input.PositionId = row.Id;
        }
        if (input.DepartmentId is long department && !await connections.Tenant.Queryable<Department>().Where(x => x.Id == department && !x.IsDeleted && x.Enabled && x.OrganizationId == organizationId).AnyAsync())
            throw new API.Tools.Common.BusinessException("部门不存在或已停用");
        if (input.PositionId is long position && !await connections.Tenant.Queryable<Position>().Where(x => x.Id == position && !x.IsDeleted && x.Enabled && x.OrganizationId == organizationId).AnyAsync())
            throw new API.Tools.Common.BusinessException("岗位不存在或已停用");
    }
}
