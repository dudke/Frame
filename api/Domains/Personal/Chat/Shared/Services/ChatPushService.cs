using API.Domains.Personal.Chat.Repositories;
using API.Infrastructure;
using Microsoft.AspNetCore.SignalR;
namespace API.Domains.Personal.Chat.Services;
/// <summary>事务提交后尽力即时推送 跨实例补偿与断线恢复由持久化版本监视器负责</summary>
public sealed class ChatPushService(ChatRepository repository, ChatAccessRepository access, ChatConnections connections,
    IHubContext<ChatHub> hub, ILogger<ChatPushService> logger)
{
    /// <summary>申请提交或处理成功后，通知申请双方补拉账号数据。</summary>
    /// <param name="requestId">已经提交成功的申请标识。</param>
    public async Task ContactsChanged(long requestId)
    {
        try
        {
            var users=await repository.ContactParticipants(requestId);
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(2));
            foreach(var entry in connections.Entries.Values.Where(x=>users.Contains(x.User)))
            {
                if(timeout.IsCancellationRequested)break;
                var allowed=await access.Allowed(entry);
                if(!allowed.Session || !allowed.Permission){entry.Abort();connections.Entries.TryRemove(entry.Id,out _);continue;}
                await hub.Clients.Client(entry.Id).SendAsync("chatChanged",timeout.Token);
            }
        }
        catch(Exception error){logger.LogWarning(error,"联系人变更已保存，即时提醒推送未完成 RequestId={RequestId}",requestId);}
    }
    /// <summary>聊天推送：通知用户聊天数据已变化。</summary>
    /// <param name="conversationId">会话标识。</param>
    public async Task Changed(long conversationId)
    {
        try
        {
            var (conversation, _) = await repository.Participant(conversationId);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            foreach (var entry in connections.Entries.Values.Where(x => x.User == conversation.LowUserId || x.User == conversation.HighUserId))
            {
                if (timeout.IsCancellationRequested) break;
                var allowed = await access.Allowed(entry);
                if (!allowed.Session || !allowed.Permission) { entry.Abort(); connections.Entries.TryRemove(entry.Id, out _); continue; }
                // 仅提示账号补拉 不携带正文 会话 ID 或客户端可选订阅组
                await hub.Clients.Client(entry.Id).SendAsync("chatChanged", timeout.Token);
            }
        }
        catch (Exception error) { logger.LogWarning(error, "聊天已保存 即时推送未完成 ConversationId={ConversationId}", conversationId); }
    }
}
