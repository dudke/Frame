using API.Entities;
using API.Infrastructure;
using API.Services;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace API.Controllers;

/// <summary>
/// 站内通知输入 接收用户必须属于当前组织
/// </summary>
/// <param name="UserId">接收用户标识</param>
/// <param name="Title">通知标题</param>
/// <param name="Content">文件流或消息正文</param>
public sealed record NotificationInput([Range(1, long.MaxValue)] long UserId, [Required, StringLength(200)] string Title, [Required, StringLength(16000)] string Content,
    [Required, StringLength(100)] string Category = "system");
/// <summary>
/// 即时邮件输入 由组织邮件服务记录草稿和发送结果
/// </summary>
/// <param name="To">收件人地址</param>
/// <param name="Subject">邮件主题</param>
/// <param name="Body">邮件正文</param>
/// <param name="Html">是否发送 HTML 正文</param>
public sealed record EmailInput([Required, EmailAddress] string To, [Required, StringLength(200)] string Subject,
    [Required, StringLength(100000)] string Body, bool Html = false);

/// <summary>
/// 当前用户通知查询及有权限的通知发送接口
/// </summary>
/// <param name="service">对应模块的业务服务</param>
[ApiController, Authorize, Route("api/notifications")]
public sealed class NotificationsController(NotificationService service) : ControllerBase
{
    /// <summary>当前组织本人全部通知标记为已读。</summary>
    [HttpPut("read-all"), AuthenticatedOnly]
    public async Task<ApiResponse<object>> ReadAll()
    {
        await service.ReadAllAsync();
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>读取当前用户全部未读通知数量。</summary>
    [HttpGet("unread-count"), AuthenticatedOnly]
    public async Task<ApiResponse<int>> Unread() => ApiResponse<int>.Create(HttpContext, await service.UnreadAsync());

    /// <summary>按名称或账号搜索当前组织收件人。</summary>
    [HttpGet("recipients"), Permission("notifications:send")]
    public async Task<ApiResponse<object>> Recipients([FromQuery, StringLength(100)] string keyword = "")
        => ApiResponse<object>.Create(HttpContext, await service.RecipientsAsync(keyword));
    /// <summary>
    /// 读取当前用户通知 before 用于游标翻页
    /// </summary>
    /// <param name="before">分页游标 查询该主键之前的通知</param>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    [HttpGet, AuthenticatedOnly]
    public async Task<ApiResponse<List<UserNotification>>> List(long? before = null)
        => ApiResponse<List<UserNotification>>.Create(HttpContext, await service.ListAsync(before));
    /// <summary>
    /// 将当前用户可访问的通知标记为已读
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPut("{id:long}/read"), AuthenticatedOnly]
    public async Task<ApiResponse<object>> Read(long id)
    {
        await service.ReadAsync(id);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 发送消息 具体组织范围和接收对象由业务服务校验
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPost, Permission("notifications:send")]
    public async Task<ApiResponse<UserNotification>> Send(NotificationInput input, CancellationToken cancellationToken)
        => ApiResponse<UserNotification>.Create(HttpContext, await service.SendAsync(input.UserId, input.Title, input.Content, cancellationToken, input.Category));
}

/// <summary>
/// 受权限保护的邮件与命名 Webhook 发送入口
/// </summary>
/// <param name="email">当前组织邮件发送服务</param>
/// <param name="webhook">命名 Webhook 发送服务</param>
[ApiController, Authorize, Route("api/messages")]
public sealed class InfrastructureMessagingController(IEmailSender email, IWebhookSender webhook) : ControllerBase
{
    [HttpPost("email"), Permission("email:send")]
    /// <summary>
    /// 通过组织邮件服务发送邮件并保存发送记录
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    public async Task<ApiResponse<object>> Email(EmailInput input, CancellationToken cancellationToken)
    {
        await email.SendAsync(input.To, input.Subject, input.Body, input.Html, cancellationToken);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    [HttpPost("webhooks/{endpoint}"), Permission("webhook:send")]
    /// <summary>
    /// 向服务端命名的 Webhook 目标发送 JSON 消息
    /// </summary>
    /// <param name="endpoint">服务端配置的 Webhook 目标名称</param>
    /// <param name="payload">待发送的 JSON 载荷</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    public async Task<ApiResponse<object>> Webhook(string endpoint, [FromBody] JsonElement payload, CancellationToken cancellationToken)
    {
        await webhook.SendAsync(endpoint, payload, cancellationToken);
        return ApiResponse<object>.Create(HttpContext, null);
    }
}
