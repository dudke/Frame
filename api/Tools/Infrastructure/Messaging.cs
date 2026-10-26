using API.Common.Services;
using API.Domains.Logs.Repositories;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace API.Infrastructure;

/// <summary>
/// 命名 Webhook 目标与签名密钥 目标地址由服务端配置
/// </summary>
public sealed class WebhookEndpoint
{
    /// <summary>
    /// 服务端配置的回调地址
    /// </summary>
    public string Url { get; set; } = "";
    /// <summary>
    /// 用于生成请求签名的共享密钥
    /// </summary>
    public string Secret { get; set; } = "";
}
/// <summary>
/// 只允许调用服务端命名目标的 Webhook 发送契约
/// </summary>
public interface IWebhookSender
{
    /// <summary>
    /// 向服务端命名的 Webhook 目标发送 JSON 载荷并签名 支持取消
    /// </summary>
    /// <param name="endpoint">服务端配置的 Webhook 目标名称</param>
    /// <param name="payload">待发送的 JSON 载荷</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    Task SendAsync<T>(string endpoint, T payload, CancellationToken cancellationToken = default);
}

/// <summary>
/// 仅访问服务端预先配置的地址 HMAC SHA256 签名 禁用自动重定向
/// </summary>
/// <param name="clients">HTTP 客户端工厂</param>
/// <param name="configuration">应用配置</param>
public sealed class HttpWebhookSender(IHttpClientFactory clients, IConfiguration configuration) : IWebhookSender
{
    /// <summary>
    /// 向服务端命名的 Webhook 目标发送 JSON 载荷并签名 支持取消
    /// </summary>
    /// <param name="endpoint">服务端配置的 Webhook 目标名称</param>
    /// <param name="payload">待发送的 JSON 载荷</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SendAsync<T>(string endpoint, T payload, CancellationToken cancellationToken = default)
    {
        var endpoints = configuration.GetSection("Infrastructure:Webhooks:Endpoints").Get<Dictionary<string, WebhookEndpoint>>() ?? [];
        if (!endpoints.TryGetValue(endpoint, out var target)) throw new BusinessException("Webhook 目标未配置", HttpStatusCode.ServiceUnavailable);
        var body = JsonSerializer.SerializeToUtf8Bytes(payload);
        if (body.Length > 100000) throw new BusinessException("Webhook 正文过大");
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        var signed = Encoding.UTF8.GetBytes(timestamp + ".").Concat(body).ToArray();
        var signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(target.Secret), signed)).ToLowerInvariant();
        using var request = new HttpRequestMessage(HttpMethod.Post, target.Url) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Add("X-Webhook-Timestamp", timestamp);
        request.Headers.Add("X-Webhook-Signature", "sha256=" + signature);
        using var response = await clients.CreateClient("webhook").SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}

/// <summary>
/// 只允许服务器把连接加入本人所在组织分组 不开放客户端任意订阅方法
/// </summary>
/// <param name="presence">上线连接租约仓储</param>
[Authorize]
public sealed class NotificationHub(PresenceRepository presence) : Hub
{
    /// <summary>
    /// 构造组织与接收用户隔离的 SignalR 分组名
    /// </summary>
    /// <param name="organizationId">所属组织标识</param>
    /// <param name="userId">接收用户标识</param>
    /// <returns>处理后的字符串</returns>
    public static string Group(long organizationId, long userId) => $"org:{organizationId}:user:{userId}";
    /// <summary>
    /// 构造不可复用的登录会话推送分组
    /// </summary>
    /// <param name="sessionId">登录会话</param>
    /// <returns>推送分组</returns>
    public static string SessionGroup(long sessionId) => "session:" + sessionId;
    /// <summary>
    /// 根据认证用户与登录组织加入专属通知分组
    /// </summary>
    /// <returns>异步操作完成任务</returns>
    public override async Task OnConnectedAsync()
    {
        var organization = Context.GetHttpContext()!.RequestServices.GetRequiredService<OrganizationContext>();
        if (!long.TryParse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier), out var user)) throw new HubException("无效身份");
        if (!long.TryParse(Context.User?.FindFirstValue("sid"), out var sessionId)) throw new HubException("无效会话");
        await Groups.AddToGroupAsync(Context.ConnectionId, SessionGroup(sessionId));
        if (organization.Id == null) { await base.OnConnectedAsync(); return; }
        await Groups.AddToGroupAsync(Context.ConnectionId, Group(organization.RequiredId, user));
        var http = Context.GetHttpContext();
        await presence.ConnectAsync(Context.ConnectionId, sessionId, user, organization.RequiredId,
            RequestClient.Ip(http), RequestClient.UserAgent(http));
        var webSessions = await presence.WebSessionIdsAsync(organization.RequiredId, user);
        if (webSessions.Length > 0)
            await Clients.Groups(webSessions.Select(SessionGroup).ToArray()).SendAsync("miniProgramPresenceChanged");
        await base.OnConnectedAsync();
    }
    /// <summary>
    /// 仅查询本人登录组织的小程序在线状态 不接受客户端身份参数
    /// </summary>
    /// <returns>在线状态及真实登录时间</returns>
    public async Task<object> MiniProgramPresence()
    {
        if (!long.TryParse(Context.User?.FindFirstValue("sid"), out var sessionId)
            || !await presence.HeartbeatAsync(Context.ConnectionId, sessionId)) { Context.Abort(); throw new HubException("无效会话"); }
        var organization = Context.GetHttpContext()!.RequestServices.GetRequiredService<OrganizationContext>();
        var user = long.Parse(Context.User!.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var loginAt = await presence.MiniProgramLoginAsync(organization.RequiredId, user);
        return new { online = loginAt != null, loginAt };
    }

    /// <summary>
    /// 只续期当前已认证的服务器连接 不接受客户端用户或组织参数
    /// </summary>
    /// <returns>心跳处理任务</returns>
    public async Task Heartbeat()
    {
        if (!long.TryParse(Context.User?.FindFirstValue("sid"), out var sessionId)
            || !await presence.HeartbeatAsync(Context.ConnectionId, sessionId)) Context.Abort();
    }
    /// <summary>
    /// 连接结束后缩短租约 留出页面刷新及自动重连宽限
    /// </summary>
    /// <param name="exception">连接中断原因</param>
    /// <returns>断开处理任务</returns>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        try { await presence.DisconnectAsync(Context.ConnectionId); }
        finally { await base.OnDisconnectedAsync(exception); }
    }
}
