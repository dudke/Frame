using API.Entities;
using API.Infrastructure;
using API.Repositories;
using API.Tools.Common;
using Microsoft.AspNetCore.SignalR;

namespace API.Services;

/// <summary>
/// 通知创建后推送的消息载荷 雪花标识以字符串传输
/// </summary>
/// <param name="Id">记录主键</param>
/// <param name="OrganizationId">所属组织标识</param>
/// <param name="UserId">接收用户标识</param>
/// <param name="Title">通知标题</param>
/// <param name="Content">文件流或消息正文</param>
/// <param name="CreatedAt">记录创建时间 使用 UTC</param>
public sealed record NotificationCreated(string Id, string OrganizationId, string UserId, string Title, string Content, DateTime CreatedAt);

/// <summary>
/// 站内通知先持久化 推送失败时仍可通过列表读取
/// </summary>
/// <param name="repository">组织数据访问仓储</param>
/// <param name="identity">用户与组织成员仓储</param>
/// <param name="current">当前认证用户</param>
/// <param name="hub">SignalR 用户通知推送上下文</param>
/// <param name="logger">结构化日志记录器</param>
public sealed class NotificationService(InfrastructureRepository repository, IdentityRepository identity, CurrentUser current,
    IHubContext<NotificationHub> hub, ILogger<NotificationService> logger)
{
    /// <summary>
    /// 分页游标读取当前用户的组织内通知
    /// </summary>
    /// <param name="before">分页游标 查询该主键之前的通知</param>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public Task<List<UserNotification>> ListAsync(long? before) => repository.NotificationsAsync(current.Id, before);
    /// <summary>
    /// 将属于当前用户的通知标记为已读
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>异步操作完成任务</returns>
    public Task ReadAsync(long id) => repository.MarkReadAsync(id, current.Id);
    /// <summary>
    /// 验证接收人组织成员身份 先持久化再通过 SignalR 推送
    /// </summary>
    /// <param name="userId">接收用户标识</param>
    /// <param name="title">通知标题</param>
    /// <param name="content">文件流或消息正文</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<UserNotification> SendAsync(long userId, string title, string content, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200 || content.Length > 16000) throw new BusinessException("通知标题或正文长度无效");
        var member = await identity.MemberAsync(userId, current.OrganizationId);
        if (member is null || !member.Enabled || member.IsDeleted) throw new BusinessException("收件人不是本组织启用成员");
        var row = new UserNotification { UserId = userId, Title = title, Content = content,
            OrganizationId = current.OrganizationId, CreatedByUserId = current.Id };
        await repository.InsertNotificationAsync(row);
        try
        {
            // SignalR 使用独立 JSON 配置 显式转为字符串避免前端丢失雪花精度
            await hub.Clients.Group(NotificationHub.Group(current.OrganizationId, userId)).SendAsync("notification",
                new NotificationCreated(row.Id.ToString(), current.OrganizationId.ToString(), userId.ToString(), title, content, row.CreatedAt), cancellationToken);
        }
        catch (Exception error) { logger.LogWarning(error, "通知已保存但即时推送失败 NotificationId={NotificationId}", row.Id); }
        return row;
    }
}
