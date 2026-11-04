// 页面路由 /dashboard
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Configuration.Controllers;

/// <summary>
/// 站内通知输入 接收用户必须属于当前组织
/// </summary>
/// <param name="UserId">接收用户标识</param>
/// <param name="Title">通知标题</param>
/// <param name="Content">文件流或消息正文</param>
/// <param name="Category">通知分类</param>
public sealed record NotificationInput([Range(1, long.MaxValue)] long UserId, [Required, StringLength(200)] string Title, [Required, StringLength(16000)] string Content,
    [Required, StringLength(100)] string Category = "system");
/// <summary>
/// 当前用户通知查询及有权限的通知发送接口
/// </summary>
/// <param name="service">对应模块的业务服务</param>
[ApiController, Authorize, Route("api/notifications")]
public sealed class NotificationsController(NotificationService service) : ControllerBase
{
    /// <summary>
    /// 当前组织本人全部通知标记为已读
    /// </summary>
    [HttpPut("read-all"), AuthenticatedOnly]
    public async Task<ApiResponse<object>> ReadAll()
    {
        await service.ReadAllAsync();
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 读取当前用户全部未读通知数量
    /// </summary>
    [HttpGet("unread-count"), AuthenticatedOnly]
    public async Task<ApiResponse<int>> Unread() => ApiResponse<int>.Create(HttpContext, await service.UnreadAsync());

    /// <summary>
    /// 按名称或账号搜索当前组织收件人
    /// </summary>
    [HttpGet("recipients"), Permission("notifications:send")]
    public async Task<ApiResponse<object>> Recipients([FromQuery, StringLength(100)] string keyword = "")
        => ApiResponse<object>.Create(HttpContext, await service.RecipientsAsync(keyword));
    /// <summary>
    /// 读取当前用户通知 before 用于游标翻页
    /// </summary>
    /// <param name="before">分页游标 查询该主键之前的通知</param>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    [HttpGet, AuthenticatedOnly]
    public async Task<ApiResponse<List<API.Domains.Configuration.Dtos.NotificationItemDto>>> List(long? before = null)
        => ApiResponse<List<API.Domains.Configuration.Dtos.NotificationItemDto>>.Create(HttpContext, await service.ListAsync(before));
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
