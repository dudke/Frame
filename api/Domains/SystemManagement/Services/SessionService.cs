using API.Authentication.Entities;
using API.Authentication.Repositories;
using API.Authentication.Services;
using API.Common.Repositories;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using Microsoft.AspNetCore.SignalR;
using API.Tools.Common;

namespace API.Domains.SystemManagement.Services;

/// <summary>
/// 会话管理 不返回刷新令牌或摘要 撤销操作按目标组织检查
/// </summary>
/// <param name="sessions">按组织和权限查询会话</param>
/// <param name="current">管理账号</param>
/// <param name="unit">主库事务边界</param>
/// <param name="identity">精确撤销会话与刷新凭据</param>
/// <param name="hub">会话状态推送</param>
/// <param name="logger">通知失败日志</param>
public sealed class SessionService(IRepository<AuthSession> sessions, CurrentUser current, DatabaseUnitOfWork unit,
    IdentityRepository identity, IHubContext<NotificationHub> hub, ILogger<SessionService> logger)
{
    /// <summary>
    /// 校验目标组织管理资格
    /// </summary>
    /// <returns>检查任务</returns>
    private async Task RequireManagementAsync()
    {
        if (!current.IsAdministrator && await current.MemberAsync() is not { IsOrganizationAdministrator: true })
            throw new BusinessException("没有目标组织的会话管理资格", HttpStatusCode.Forbidden);
    }
    /// <summary>
    /// 查询目标组织会话
    /// </summary>
    /// <param name="query">查询</param>
    /// <returns>会话分页</returns>
    public async Task<PageResponse<AuthSession>> PageAsync(PageQuery query)
    {
        await RequireManagementAsync();
        return await sessions.PageAsync(query, x => !x.IsDeleted && x.ExpiresAt > DateTime.UtcNow);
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
            var session = await sessions.GetAsync(id) ?? throw new BusinessException("会话不存在或无权访问", HttpStatusCode.NotFound);
            await unit.LockAsync("user:" + session.UserId);
            await identity.RevokeSessionAsync(session.Id, session.UserId, current.Id);
            // 同事务确认状态写入成功 失败不能向管理页面报告已退出
            if (await identity.SessionAsync(session.Id) is not null)
                throw new BusinessException("会话退出失败 请刷新后重试");
            return true;
        }, "session:" + id, catalog: true);
        // 仅在提交后通知指定会话 不影响同账号允许保留的其他登录
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await hub.Clients.Group(NotificationHub.SessionGroup(id)).SendAsync("sessionRevoked", timeout.Token).WaitAsync(timeout.Token);
        }
        catch (Exception error) { logger.LogWarning(error, "管理撤销会话已提交 推送失败 SessionId={SessionId}", id); }
    }
}
