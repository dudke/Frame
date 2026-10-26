using API.Domains.Personal.Repositories;
using API.Domains.Personal.Chat.Repositories;
using API.Domains.Personal.Chat.Entities;
using API.Domains.Personal.Chat.Dtos;
using API.Tools.Common;
namespace API.Domains.Personal.Chat.Services;
public sealed class ChatService(ChatRepository repository, ChatPushService push)
{
    private AccountFeatureRepository Store => repository.Store;
    // 第一版所有关系和消息变更共用短平台事务锁，避免申请/屏蔽/发送的交错越过关系边界。
    private Task<T> Write<T>(Func<Task<T>> action) => Store.Transaction("chat-v1:write", action);
    public Task<object[]> Find(string name) => repository.Find(name);
    public Task<object> Contacts(int page, int size) => repository.Contacts(page, size);
    public Task<object> ContactPage(int page,int size,string tab,string? filters)=>repository.ContactPage(page,size,tab,filters);
    public Task<object> Conversations(int page, int size, string? keyword = null) => repository.Conversations(page, size, keyword);
    public Task<object> Messages(long id, long before, long after, int size, string? filters = null) => repository.Messages(id, before, after, size, filters);
    public Task<object> Unread() => repository.UnreadTotal();
    public Task<long> Apply(ChatContactInput input) => Write(async () => await Store.Command(input.ClientRequestId, "chat-contacts:apply", input, async () =>
    {
        var target = input.TargetUserId; if (target == Store.Actor) throw new BusinessException("不能添加自己");
        await repository.Account(target);
        var low = Math.Min(Store.Actor, target); var high = Math.Max(Store.Actor, target);
        if (await repository.Blocked(Store.Actor, target) || await Store.Db.Queryable<ChatContact>().Where(x => !x.IsDeleted && x.Active && x.LowUserId == low && x.HighUserId == high).AnyAsync()) throw new BusinessException("联系人关系不可用");
        var row = await Store.Db.Queryable<ChatContactRequest>().Where(x => x.LowUserId == low && x.HighUserId == high).FirstAsync();
        if (row != null && row.Status == "pending") throw new BusinessException("已有待处理的联系人申请");
        var since = DateTime.UtcNow.AddMinutes(-1);
        if (await Store.Own<API.Domains.Personal.Entities.PersonalCommand>().Where(x => x.Action == "chat-contacts:apply" && x.CreatedAt >= since).CountAsync() >= 10) throw new BusinessException("操作过于频繁，请稍后重试", HttpStatusCode.TooManyRequests);
        if (row == null) { row = new ChatContactRequest { OwnerUserId = Store.Actor, RecipientId = target, LowUserId = low, HighUserId = high }; await Store.Insert(row); }
        else { row.OwnerUserId = Store.Actor; row.RecipientId = target; row.Status = "pending"; row.IsDeleted = false; await Store.Save(row); }
        return row.Id;
    }));
    public Task<long> Handle(long id, ChatHandleInput input) => Write(async () => await Store.Command(input.ClientRequestId, "chat-contacts:handle:" + id, input, async () =>
    {
        var row = await Store.Db.Queryable<ChatContactRequest>().Where(x => x.Id == id && x.RecipientId == Store.Actor && !x.IsDeleted).FirstAsync() ?? throw new BusinessException("申请不存在或无权访问");
        AccountFeatureRepository.Check(row, input.Version);
        if (row.Status != "pending") throw new BusinessException("申请已处理");
        if (input.Accept)
        {
            await repository.Account(row.OwnerUserId);
            if (await repository.Blocked(Store.Actor, row.OwnerUserId)) throw new BusinessException("联系人关系不可用");
            var contact = await Store.Db.Queryable<ChatContact>().Where(x => x.LowUserId == row.LowUserId && x.HighUserId == row.HighUserId).FirstAsync();
            if (contact == null) await Store.Insert(new ChatContact { OwnerUserId = row.LowUserId, LowUserId = row.LowUserId, HighUserId = row.HighUserId });
            else { contact.Active = true; contact.IsDeleted = false; await Store.Save(contact); }
        }
        row.Status = input.Accept ? "accepted" : "rejected"; await Store.Save(row); return id;
    }));
    public Task<long> Remove(ChatContactInput input) => Write(async () => await Store.Command(input.ClientRequestId, "chat-contacts:remove", input, async () =>
    {
        var low = Math.Min(Store.Actor, input.TargetUserId); var high = Math.Max(Store.Actor, input.TargetUserId);
        var row = await Store.Db.Queryable<ChatContact>().Where(x => x.LowUserId == low && x.HighUserId == high && !x.IsDeleted && x.Active).FirstAsync() ?? throw new BusinessException("联系人关系不可用");
        AccountFeatureRepository.Check(row, input.Version); row.Active = false; row.IsDeleted = true; await Store.Save(row); return row.Id;
    }));
    public Task<long> Block(ChatContactInput input, bool blocked) => Write(async () => await Store.Command(input.ClientRequestId, "chat-contacts:block:" + blocked, input, async () =>
    {
        if (input.TargetUserId == Store.Actor) throw new BusinessException("不能添加自己");
        await repository.Account(input.TargetUserId);
        var row = await Store.Db.Queryable<ChatBlock>().Where(x => x.OwnerUserId == Store.Actor && x.TargetUserId == input.TargetUserId).FirstAsync();
        if (row == null) { row = new ChatBlock { OwnerUserId = Store.Actor, TargetUserId = input.TargetUserId, IsDeleted = !blocked }; await Store.Insert(row); }
        else { AccountFeatureRepository.Check(row, input.Version); row.IsDeleted = !blocked; await Store.Save(row); }
        return row.Id;
    }));
    public Task<long> Open(ChatContactInput input) => Write(async () => await Store.Command(input.ClientRequestId, "chat-messages:open", input, async () =>
    {
        await repository.RequireContact(input.TargetUserId);
        var low = Math.Min(Store.Actor, input.TargetUserId); var high = Math.Max(Store.Actor, input.TargetUserId);
        var conversation = await Store.Db.Queryable<ChatConversation>().Where(x => x.LowUserId == low && x.HighUserId == high).FirstAsync();
        if (conversation == null)
        {
            conversation = new ChatConversation { OwnerUserId = low, LowUserId = low, HighUserId = high }; await Store.Insert(conversation);
            foreach (var owner in new[] { low, high }) await Store.Insert(new ChatMember { OwnerUserId = owner, ConversationId = conversation.Id, UpdatedAt = DateTime.UtcNow });
        }
        else { var (_, member) = await repository.Participant(conversation.Id); member.Hidden = false; await Store.Save(member); }
        return conversation.Id;
    }));
    public async Task<ChatMessage> Send(long id, ChatSendInput input)
    {
        var messageId = await Write(async () =>
        {
            await repository.Participant(id);
            return await Store.Command(input.ClientRequestId, "chat-messages:send:" + id, input, async () =>
            {
                var (conversation, _) = await repository.Participant(id);
                var other = conversation.LowUserId == Store.Actor ? conversation.HighUserId : conversation.LowUserId;
                await repository.RequireContact(other);
                var since = DateTime.UtcNow.AddMinutes(-1);
                if (await Store.Own<ChatMessage>().Where(x => x.CreatedAt >= since).CountAsync() >= 60) throw new BusinessException("操作过于频繁，请稍后重试", HttpStatusCode.TooManyRequests);
                var attachment=input.AttachmentId is long attachmentId ? await Store.Get<ChatAttachment>(attachmentId) : null;
                if(attachment!=null && (attachment.ConversationId!=id || attachment.MessageId!=null)) throw new BusinessException("附件不属于当前会话或已发送");
                var body = attachment==null ? AccountFeatureRepository.Text(input.Body,4000,true) : attachment.FileName;
                conversation.LastSequence++; await Store.Save(conversation);
                var message = new ChatMessage { OwnerUserId = Store.Actor, ConversationId = id, Sequence = conversation.LastSequence, ClientRequestId = Guid.Parse(input.ClientRequestId).ToString("N"), Body = body };
                try { await Store.Insert(message); }
                catch { throw new BusinessException("消息保存失败，请重试", HttpStatusCode.ServiceUnavailable); }
                if(attachment!=null){attachment.MessageId=message.Id;await Store.Save(attachment);}
                foreach (var member in await Store.Db.Queryable<ChatMember>().Where(x => x.ConversationId == id && !x.IsDeleted).ToListAsync())
                { member.Hidden = false; member.LastMessageAt = message.CreatedAt; await Store.Save(member); }
                return message.Id;
            });
        });
        var saved = await Store.Get<ChatMessage>(messageId);
        saved.Attachment=await Store.Own<ChatAttachment>().Where(x=>x.MessageId==saved.Id).FirstAsync();
        await push.Changed(id);
        return saved;
    }
    public Task<long> Read(long id, ChatReadInput input) => Write(async () =>
    {
        var (_, member) = await repository.Participant(id);
        var message = await Store.Db.Queryable<ChatMessage>().Where(x => x.Id == input.MessageId && x.ConversationId == id && !x.IsDeleted).FirstAsync() ?? throw new BusinessException("已读消息无效");
        if (message.Sequence > member.ReadSequence) { member.ReadSequence = message.Sequence; await Store.Save(member); }
        return member.ReadSequence;
    });
    public Task<long> Preferences(long id, ChatPreferenceInput input) => Write(async () => await Store.Command(input.ClientRequestId, "chat-messages:preferences:" + id, input, async () =>
    {
        var (_, member) = await repository.Participant(id); AccountFeatureRepository.Check(member, input.Version);
        member.Hidden = input.Hidden; member.Pinned = input.Pinned; await Store.Save(member); return id;
    }));
}
