using API.Entities;
using API.Repositories;
using API.Tools.Common;

namespace API.Services;

/// <summary>
/// 会话管理 不返回刷新令牌或摘要 撤销操作按目标组织检查
/// </summary>
public sealed class SessionService(IRepository<AuthSession> sessions, CurrentUser current, DatabaseUnitOfWork unit)
{
    /// <summary>
    /// 校验目标组织管理资格
    /// </summary>
    /// <returns>检查任务</returns>
    private async Task RequireManagementAsync()
    {
        if (!current.IsAdministrator && await current.MemberAsync() is not { IsOrganizationAdministrator: true })
            throw new BusinessException("没有目标组织的会话管理资格", 403);
    }
    /// <summary>
    /// 查询目标组织会话
    /// </summary>
    /// <param name="query">查询</param>
    /// <returns>会话分页</returns>
    public async Task<PageResponse<AuthSession>> PageAsync(PageQuery query)
    {
        await RequireManagementAsync();
        return await sessions.PageAsync(query);
    }
    /// <summary>
    /// 撤销目标组织会话 刷新令牌校验同步失效
    /// </summary>
    /// <param name="id">会话</param>
    /// <returns>撤销任务</returns>
    public async Task RevokeAsync(long id)
    {
        await RequireManagementAsync();
        await unit.ExecuteAsync(async () =>
        {
            await unit.LockAsync("session:" + id);
            var session = await sessions.GetAsync(id) ?? throw new BusinessException("会话不存在或无权访问", 404);
            await sessions.SoftDeleteAsync(session);
            return true;
        }, "management:" + current.OrganizationId, catalog: true);
    }
}
