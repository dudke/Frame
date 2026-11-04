using Quartz;
using API.Domains.Personal.Chat.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;
using System.Security.Claims;
namespace API.Infrastructure;

/// <summary>活动聊天连接及其授权快照</summary>
/// <param name="Id">标识。</param>
/// <param name="User">用户标识。</param>
/// <param name="Session">认证会话标识。</param>
/// <param name="Organization">组织标识。</param>
/// <param name="Stamp">安全戳。</param>
/// <param name="Abort">中止连接的回调。</param>
public sealed record ChatConnection(string Id, long User, long Session, long Organization, string Stamp, Action Abort)
{
    /// <summary>授权快照。</summary>
    public string Snapshot { get; set; } = "";
}
/// <summary>活动聊天连接集合</summary>
public sealed class ChatConnections
{
    /// <summary>活动连接集合。</summary>
    public ConcurrentDictionary<string, ChatConnection> Entries { get; } = new();
}
/// <summary>聊天实时通知中心</summary>
/// <param name="registry">聊天连接注册表。</param>
/// <param name="access">聊天访问授权仓储。</param>
[Authorize]
public sealed class ChatHub(ChatConnections registry, ChatAccessRepository access) : Hub
{
    /// <summary>聊天实时通知中心：登记已认证的聊天连接。</summary>
    public override async Task OnConnectedAsync()
    {
        if (!long.TryParse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier), out var user)
            || !long.TryParse(Context.User?.FindFirstValue("sid"), out var session)
            || !long.TryParse(Context.User?.FindFirstValue("org"), out var organization)) { Context.Abort(); return; }
        var entry = new ChatConnection(Context.ConnectionId, user, session, organization, Context.User?.FindFirstValue("stamp") ?? "", Context.Abort);
        var allowed = await access.Allowed(entry);
        if (!allowed.Session || !allowed.Permission) { Context.Abort(); return; }
        // 客户端连接完成后会主动同步 预置基线 避免首次巡检再发一次无变化补拉
        entry.Snapshot = await access.Snapshot(user);
        await Groups.AddToGroupAsync(entry.Id, NotificationHub.SessionGroup(session));
        registry.Entries[entry.Id] = entry;
        await base.OnConnectedAsync();
    }
    /// <summary>聊天实时通知中心：移除断开的聊天连接。</summary>
    /// <param name="exception">断开连接的异常。</param>
    public override Task OnDisconnectedAsync(Exception? exception) { registry.Entries.TryRemove(Context.ConnectionId, out _); return base.OnDisconnectedAsync(exception); }
    // 无订阅/加组方法 连接只接收账号状态失效事件 正文始终经过 HTTP 权限和参与者校验
}
/// <summary>只比较结构化版本 每三秒检查长连接有效性 变化时推送无正文的补拉事件</summary>
[DisallowConcurrentExecution]
public sealed class ChatConnectionMonitor(IServiceScopeFactory scopes, ChatConnections registry, IHubContext<ChatHub> hub, ILogger<ChatConnectionMonitor> logger) : IJob
{
    /// <summary>聊天连接授权监视任务：持续检查连接并断开失效会话。</summary>
    /// <param name="context">Quartz 任务上下文。</param>
    public async Task Execute(IJobExecutionContext context)
    {
        var stoppingToken = context.CancellationToken;
        {
            // 同账号多标签共用一次快照查询 各连接的会话仍分别验证
            var snapshots = new Dictionary<long, string>();
            foreach (var entry in registry.Entries.Values)
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var access = scope.ServiceProvider.GetRequiredService<ChatAccessRepository>();
                    var allowed = await access.Allowed(entry);
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken); timeout.CancelAfter(TimeSpan.FromSeconds(2));
                    if (!allowed.Session || !allowed.Permission)
                    {
                        try { await hub.Clients.Client(entry.Id).SendAsync(allowed.Session ? "chatAccessRevoked" : "sessionRevoked", timeout.Token); }
                        finally { entry.Abort(); registry.Entries.TryRemove(entry.Id, out _); }
                        continue;
                    }
                    if (!snapshots.TryGetValue(entry.User, out var snapshot)) snapshots[entry.User] = snapshot = await access.Snapshot(entry.User);
                    if (entry.Snapshot != snapshot)
                    {
                        await hub.Clients.Client(entry.Id).SendAsync("chatChanged", timeout.Token);
                        entry.Snapshot = snapshot;
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
                catch (Exception error)
                {
                    // 验证失败时关闭连接 禁止沿用撤销前授权 HTTP 补拉可恢复
                    entry.Abort(); registry.Entries.TryRemove(entry.Id, out _);
                    logger.LogWarning(error, "聊天连接校验失败");
                }
            }
        }
    }
}
