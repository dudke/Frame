using static API.Domains.Personal.Repositories.AccountFeatureRepository;
using API.Domains.Personal.Repositories;
using API.Domains.Personal.Chat.Entities;
using API.Domains.SystemManagement.Entities;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Personal.Chat.Repositories;
public sealed class ChatRepository(AccountFeatureRepository store, API.Tools.Common.FrameworkOptions options)
{
    public AccountFeatureRepository Store => store;
    public async Task<User> Account(long id) => await store.Db.Queryable<User>().Where(x => x.Id == id && x.Enabled && !x.IsDeleted).FirstAsync()
        ?? throw new BusinessException("账号不可用");
    public static object Public(User row) => new { row.Id, row.UserName, name = row.DisplayName, row.AvatarData };
    public async Task<object[]> Find(string name)
    {
        var exact = AccountFeatureRepository.Text(name, 100, true).ToUpperInvariant();
        var users = await store.Db.Queryable<User>().Where(x => x.NormalizedUserName == exact && x.Id != store.Actor && x.Enabled && !x.IsDeleted).Take(1).ToListAsync();
        var result = new List<object>();
        foreach (var user in users)
        {
            var block = await store.Db.Queryable<ChatBlock>().Where(x => x.OwnerUserId == store.Actor && x.TargetUserId == user.Id).FirstAsync();
            result.Add(new { user.Id, user.UserName, name = user.DisplayName, user.AvatarData, blockVersion = block?.Version ?? 0 });
        }
        return result.ToArray();
    }
    public Task<bool> Blocked(long first, long second) => store.Db.Queryable<ChatBlock>().Where(x => !x.IsDeleted && (x.OwnerUserId == first && x.TargetUserId == second || x.OwnerUserId == second && x.TargetUserId == first)).AnyAsync();
    public async Task RequireContact(long other)
    {
        if (other == store.Actor) throw new BusinessException("不能添加自己");
        await Account(other);
        var low = Math.Min(store.Actor, other); var high = Math.Max(store.Actor, other);
        if (await Blocked(store.Actor, other) || !await store.Db.Queryable<ChatContact>().Where(x => !x.IsDeleted && x.Active && x.LowUserId == low && x.HighUserId == high).AnyAsync()) throw new BusinessException("联系人关系不可用");
    }
    public async Task<(ChatConversation Conversation, ChatMember Member)> Participant(long id)
    {
        var member = await store.Own<ChatMember>().Where(x => x.ConversationId == id).FirstAsync();
        var conversation = await store.Db.Queryable<ChatConversation>().Where(x => x.Id == id && !x.IsDeleted && (x.LowUserId == store.Actor || x.HighUserId == store.Actor)).FirstAsync();
        if (member == null || conversation == null) throw new BusinessException("会话不存在或无权访问", HttpStatusCode.NotFound);
        return (Utc(conversation)!, Utc(member)!);
    }
    public async Task<object> Contacts(int page, int size)
    {
        AccountFeatureRepository.Page(page, size);
        var query = store.Db.Queryable<ChatContact>().Where(x => !x.IsDeleted && x.Active && (x.LowUserId == store.Actor || x.HighUserId == store.Actor));
        var contacts = await query.OrderBy(x => x.Id).ToPageListAsync(page, size); var items = new List<object>();
        foreach (var row in contacts)
        {
            var id = row.LowUserId == store.Actor ? row.HighUserId : row.LowUserId;
            var account = await store.Db.Queryable<User>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
            var ownBlock = await store.Db.Queryable<ChatBlock>().Where(x => x.OwnerUserId == store.Actor && x.TargetUserId == id).FirstAsync();
            if (account != null) items.Add(new { contact = Utc(row), user = Public(account), blocked = await Blocked(store.Actor, id), blockVersion = ownBlock?.Version ?? 0 });
        }
        var applications = await store.Db.Queryable<ChatContactRequest>().Where(x => !x.IsDeleted && (x.OwnerUserId == store.Actor || x.RecipientId == store.Actor)).OrderBy(x => x.UpdatedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc).ToPageListAsync(page, size);
        var requests = new List<object>();
        foreach (var row in applications)
        {
            var id = row.OwnerUserId == store.Actor ? row.RecipientId : row.OwnerUserId;
            var account = await store.Db.Queryable<User>().Where(x => x.Id == id).FirstAsync();
            if (account != null) requests.Add(new { request = Utc(row), user = Public(account), incoming = row.RecipientId == store.Actor });
        }
        var blockQuery = store.Own<ChatBlock>(); var blocks = new List<object>();
        foreach (var row in await blockQuery.OrderBy(x => x.Id).ToPageListAsync(page, size))
        { var account = await store.Db.Queryable<User>().Where(x => x.Id == row.TargetUserId).FirstAsync(); if (account != null) blocks.Add(new { block = Utc(row), user = Public(account) }); }
        return new { items, total = await query.CountAsync(), requests, requestTotal = await store.Db.Queryable<ChatContactRequest>().Where(x => !x.IsDeleted && (x.OwnerUserId == store.Actor || x.RecipientId == store.Actor)).CountAsync(), blocks, blockTotal = await blockQuery.CountAsync() };
    }
    public static readonly FieldDefinition[] ContactFields=[new("name","显示名称","text",true,false),new("userName","登录账号","text",true,false),new("status","状态","text",true,false),new("createdAt","创建时间","date",true,false),new("incoming","收到的申请","boolean",true,false),new("blocked","已屏蔽","boolean",true,false)];
    public async Task<object> ContactPage(int page,int size,string tab,string? filters)
    {
        AccountFeatureRepository.Page(page,size);
        var actor=store.Actor;
        ISugarQueryable<API.Domains.Personal.Chat.Dtos.ChatContactRow> query;
        if(tab=="contacts")
            query=store.Db.Queryable<ChatContact,User>((c,u)=>new JoinQueryInfos(JoinType.Inner,u.Id==SqlFunc.IIF(c.LowUserId==actor,c.HighUserId,c.LowUserId)))
                .Where((c,u)=>!c.IsDeleted&&c.Active&&(c.LowUserId==actor||c.HighUserId==actor)&&!u.IsDeleted)
                .Select((c,u)=>new API.Domains.Personal.Chat.Dtos.ChatContactRow{Id=c.Id,TargetUserId=u.Id,Name=u.DisplayName,UserName=u.UserName,AvatarData=u.AvatarData,Status=SqlFunc.IIF(SqlFunc.Subqueryable<ChatBlock>().Where(b=>!b.IsDeleted&&(b.OwnerUserId==actor&&b.TargetUserId==u.Id||b.OwnerUserId==u.Id&&b.TargetUserId==actor)).Any(),"blocked","active"),Incoming=false,BlockVersion=0,Version=c.Version,CreatedAt=c.CreatedAt,
                    Blocked=SqlFunc.Subqueryable<ChatBlock>().Where(b=>!b.IsDeleted&&(b.OwnerUserId==actor&&b.TargetUserId==u.Id||b.OwnerUserId==u.Id&&b.TargetUserId==actor)).Any()}).MergeTable();
        else if(tab=="requests")
            query=store.Db.Queryable<ChatContactRequest,User>((r,u)=>new JoinQueryInfos(JoinType.Inner,u.Id==SqlFunc.IIF(r.OwnerUserId==actor,r.RecipientId,r.OwnerUserId)))
                .Where((r,u)=>!r.IsDeleted&&(r.OwnerUserId==actor||r.RecipientId==actor)&&!u.IsDeleted)
                .Select((r,u)=>new API.Domains.Personal.Chat.Dtos.ChatContactRow{Id=r.Id,TargetUserId=u.Id,Name=u.DisplayName,UserName=u.UserName,AvatarData=u.AvatarData,Status=r.Status,Blocked=false,BlockVersion=0,Incoming=r.RecipientId==actor,Version=r.Version,CreatedAt=r.CreatedAt}).MergeTable();
        else if(tab=="blocks")
            query=store.Db.Queryable<ChatBlock,User>((b,u)=>new JoinQueryInfos(JoinType.Inner,u.Id==b.TargetUserId))
                .Where((b,u)=>!b.IsDeleted&&b.OwnerUserId==actor&&!u.IsDeleted)
                .Select((b,u)=>new API.Domains.Personal.Chat.Dtos.ChatContactRow{Id=b.Id,TargetUserId=u.Id,Name=u.DisplayName,UserName=u.UserName,AvatarData=u.AvatarData,Status="blocked",Incoming=false,Blocked=true,Version=b.Version,BlockVersion=b.Version,CreatedAt=b.CreatedAt}).MergeTable();
        else throw new BusinessException("查询参数无效");
        var predicate=FieldCatalog.Predicate<API.Domains.Personal.Chat.Dtos.ChatContactRow>(filters,options,definitions:ContactFields);
        if(predicate!=null)query=query.Where(predicate);
        var total=await query.CountAsync();
        var items=await query.OrderBy(x=>x.CreatedAt,OrderByType.Desc).OrderBy(x=>x.Id,OrderByType.Desc).ToPageListAsync(page,size);
        var targets=items.Select(x=>x.TargetUserId).ToArray();
        var ownBlocks=targets.Length==0?new List<ChatBlock>():await store.Db.Queryable<ChatBlock>().Where(x=>x.OwnerUserId==actor&&targets.Contains(x.TargetUserId)).ToListAsync();
        foreach(var row in items){row.CreatedAt=UtcTime.FromDatabase(row.CreatedAt);row.BlockVersion=ownBlocks.FirstOrDefault(x=>x.TargetUserId==row.TargetUserId)?.Version??0;}
        return new {items,total,page,pageSize=size};
    }
    public async Task<object> Conversations(int page, int size, string? keyword = null)
    {
        AccountFeatureRepository.Page(page, size);
        var search=AccountFeatureRepository.Text(keyword,100).ToLowerInvariant();var actor=store.Actor;
        var query = store.Own<ChatMember>().Where(x => !x.Hidden)
            .WhereIF(search!="",member=>SqlFunc.Subqueryable<ChatConversation>().Where(conversation=>conversation.Id==member.ConversationId&&!conversation.IsDeleted&&(conversation.LowUserId==actor||conversation.HighUserId==actor)
                &&SqlFunc.Subqueryable<User>().Where(user=>user.Id==SqlFunc.IIF(conversation.LowUserId==actor,conversation.HighUserId,conversation.LowUserId)&&(user.DisplayName.ToLower().Contains(search)||user.UserName.ToLower().Contains(search))).Any()).Any());
        var members = await query.OrderBy(x => x.Pinned, OrderByType.Desc).OrderBy(x => x.LastMessageAt, OrderByType.Desc).OrderBy(x => x.Id).ToPageListAsync(page, size);
        var items = new List<object>();
        foreach (var member in members)
        {
            var (conversation, _) = await Participant(member.ConversationId);
            var other = conversation.LowUserId == store.Actor ? conversation.HighUserId : conversation.LowUserId;
            var user = await store.Db.Queryable<User>().Where(x => x.Id == other).FirstAsync();
            var last = await store.Db.Queryable<ChatMessage>().Where(x => x.ConversationId == conversation.Id && !x.IsDeleted).OrderBy(x => x.Sequence, OrderByType.Desc).FirstAsync();
            items.Add(new { id = conversation.Id, member = Utc(member), user = user == null ? null : Public(user), last = Utc(last), unread = await Unread(member) });
        }
        return new { items, total = await query.CountAsync() };
    }
    public Task<int> Unread(ChatMember member) => store.Db.Queryable<ChatMessage>().Where(x => !x.IsDeleted && x.ConversationId == member.ConversationId && x.Sequence > member.ReadSequence && x.OwnerUserId != store.Actor).CountAsync();
    public async Task<object> UnreadTotal()
    {
        var unread = 0;
        foreach (var member in await store.Own<ChatMember>().ToListAsync()) { await Participant(member.ConversationId); unread += await Unread(member); }
        return new { unread };
    }
    public async Task<object> Messages(long id, long before, long after, int size, string? filters = null)
    {
        var (conversation, _) = await Participant(id);
        if (before < 0 || after < 0 || before > 0 && after > 0 || before > conversation.LastSequence || after > conversation.LastSequence || size is < 1 or > 100) throw new BusinessException("消息游标无效");
        var query = store.Db.Queryable<ChatMessage>().Where(x => !x.IsDeleted && x.ConversationId == id)
            .WhereIF(before > 0, x => x.Sequence < before).WhereIF(after > 0, x => x.Sequence > after);
        var predicate=FieldCatalog.Predicate<ChatMessage>(filters,options,definitions:[new("body","消息内容","text",true,false),new("createdAt","发送时间","date",true,false)]);
        if(predicate != null) query=query.Where(predicate);
        var items = after > 0 ? await query.OrderBy(x => x.Sequence).Take(size).ToListAsync() : await query.OrderBy(x => x.Sequence, OrderByType.Desc).Take(size).ToListAsync();
        var ids=items.Select(x=>x.Id).ToArray();
        var attachments=ids.Length==0?new List<ChatAttachment>():await store.Db.Queryable<ChatAttachment>().Where(x=>x.ConversationId==id && x.MessageId!=null && ids.Contains(x.MessageId.Value) && !x.IsDeleted).ToListAsync();
        foreach(var row in items) row.Attachment=attachments.FirstOrDefault(x=>x.MessageId==row.Id);
        return new { items = Utc(items).OrderBy(x => x.Sequence), lastSequence = conversation.LastSequence, hasMore = items.Count == size };
    }
}
