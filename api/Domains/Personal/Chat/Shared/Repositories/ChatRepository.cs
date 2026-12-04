using static API.Domains.Personal.Repositories.AccountFeatureRepository;
using API.Domains.Personal.Repositories;
using API.Domains.Personal.Chat.Entities;
using API.Domains.SystemManagement.Entities;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Personal.Chat.Repositories;
/// <summary>聊天数据访问</summary>
/// <param name="store">个人功能数据仓储。</param>
/// <param name="options">运行配置。</param>
public sealed class ChatRepository(AccountFeatureRepository store, API.Tools.Common.FrameworkOptions options)
{
    /// <summary>个人功能数据仓储。</summary>
    public AccountFeatureRepository Store => store;
    /// <summary>聊天：读取账户信息。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<User> Account(long id) => await store.Db.Queryable<User>().Where(x => x.Id == id && x.Enabled && !x.IsDeleted)
        .Select(x => new User { Id = x.Id, IsAdministrator = x.IsAdministrator }).FirstAsync()
        ?? throw new BusinessException("账号不可用");
    /// <summary>聊天：提取可公开的用户信息。</summary>
    /// <param name="row">数据记录。</param>
    /// <returns>操作结果。</returns>
    public static object Public(User row, string remark = "") => new { row.Id, row.UserName, name = row.DisplayName, row.AvatarData, remark };
    /// <summary>仅获取当前账号参与的有效联系人关系。</summary>
    public async Task<ChatContact> Contact(long id) => await store.Db.Queryable<ChatContact>()
        .Where(x => x.Id == id && !x.IsDeleted && x.Active && (x.LowUserId == store.Actor || x.HighUserId == store.Actor))
        .FirstAsync() ?? throw new BusinessException("联系人不存在或无权访问", HttpStatusCode.NotFound);

    // 联系人列表与详情共用归属条件，仅投影当前账号的备注。
    private ISugarQueryable<API.Domains.Personal.Chat.Dtos.ChatContactRow> ContactQuery()
    {
        var actor = store.Actor;
        return store.Db.Queryable<ChatContact, User>((c, u) => new JoinQueryInfos(JoinType.Inner, u.Id == SqlFunc.IIF(c.LowUserId == actor, c.HighUserId, c.LowUserId)))
            .Where((c, u) => !c.IsDeleted && c.Active && (c.LowUserId == actor || c.HighUserId == actor) && !u.IsDeleted)
            .Select((c, u) => new API.Domains.Personal.Chat.Dtos.ChatContactRow
            {
                Id = c.Id, TargetUserId = u.Id, Name = u.DisplayName, UserName = u.UserName, AvatarData = u.AvatarData,
                Remark = SqlFunc.IIF(c.LowUserId == actor, c.LowRemark, c.HighRemark),
                Status = SqlFunc.IIF(SqlFunc.Subqueryable<ChatBlock>().Where(b => !b.IsDeleted && (b.OwnerUserId == actor && b.TargetUserId == u.Id || b.OwnerUserId == u.Id && b.TargetUserId == actor)).Any(), "blocked", "active"),
                Incoming = false, BlockVersion = 0, Version = c.Version, CreatedAt = c.CreatedAt,
                OwnBlocked = SqlFunc.Subqueryable<ChatBlock>().Where(b => !b.IsDeleted && b.OwnerUserId == actor && b.TargetUserId == u.Id).Any(),
                Blocked = SqlFunc.Subqueryable<ChatBlock>().Where(b => !b.IsDeleted && (b.OwnerUserId == actor && b.TargetUserId == u.Id || b.OwnerUserId == u.Id && b.TargetUserId == actor)).Any()
            }).MergeTable();
    }
    /// <summary>读取本人联系人详情及本人屏蔽版本。</summary>
    public async Task<API.Domains.Personal.Chat.Dtos.ChatContactRow> ContactDetail(long id)
    {
        var row = await ContactQuery().Where(x => x.Id == id).FirstAsync()
            ?? throw new BusinessException("联系人不存在或无权访问", HttpStatusCode.NotFound);
        row.CreatedAt = UtcTime.FromDatabase(row.CreatedAt);
        row.BlockVersion = await store.Db.Queryable<ChatBlock>().Where(x => x.OwnerUserId == store.Actor && x.TargetUserId == row.TargetUserId).Select(x => x.Version).FirstAsync();
        return row;
    }
    /// <summary>聊天：搜索可联系的用户。</summary>
    /// <param name="name">名称。</param>
    /// <returns>操作结果。</returns>
    public async Task<object[]> Find(string name)
    {
        var exact = AccountFeatureRepository.Text(name, 100, true).ToUpperInvariant();
        var users = await store.Db.Queryable<User>().Where(x => x.NormalizedUserName == exact && x.Id != store.Actor && x.Enabled && !x.IsDeleted)
            .Take(1).Select(x => new User { Id = x.Id, UserName = x.UserName, DisplayName = x.DisplayName, AvatarData = x.AvatarData }).ToListAsync();
        var result = new List<object>();
        foreach (var user in users)
        {
            var block = await store.Db.Queryable<ChatBlock>().Where(x => x.OwnerUserId == store.Actor && x.TargetUserId == user.Id).FirstAsync();
            result.Add(new { user.Id, user.UserName, name = user.DisplayName, user.AvatarData, blockVersion = block?.Version ?? 0 });
        }
        return result.ToArray();
    }
    /// <summary>聊天：检查双方是否存在屏蔽关系。</summary>
    /// <param name="first">第一位用户标识。</param>
    /// <param name="second">第二位用户标识。</param>
    /// <returns>操作结果。</returns>
    public Task<bool> Blocked(long first, long second) => store.Db.Queryable<ChatBlock>().Where(x => !x.IsDeleted && (x.OwnerUserId == first && x.TargetUserId == second || x.OwnerUserId == second && x.TargetUserId == first)).AnyAsync();
    /// <summary>聊天：校验双方存在有效联系人关系。</summary>
    /// <param name="other">另一方用户标识。</param>
    public async Task RequireContact(long other)
    {
        if (other == store.Actor) throw new BusinessException("不能添加自己");
        await Account(other);
        var low = Math.Min(store.Actor, other); var high = Math.Max(store.Actor, other);
        if (await Blocked(store.Actor, other) || !await store.Db.Queryable<ChatContact>().Where(x => !x.IsDeleted && x.Active && x.LowUserId == low && x.HighUserId == high).AnyAsync()) throw new BusinessException("联系人关系不可用");
    }
    /// <summary>聊天：校验当前用户属于指定会话。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<(ChatConversation Conversation, ChatMember Member)> Participant(long id)
    {
        var member = await store.Own<ChatMember>().Where(x => x.ConversationId == id).FirstAsync();
        var conversation = await store.Db.Queryable<ChatConversation>().Where(x => x.Id == id && !x.IsDeleted && (x.LowUserId == store.Actor || x.HighUserId == store.Actor)).FirstAsync();
        if (member == null || conversation == null) throw new BusinessException("会话不存在或无权访问", HttpStatusCode.NotFound);
        return (Utc(conversation)!, Utc(member)!);
    }
    /// <summary>仅当前申请双方可发出无正文的变更提示。</summary>
    /// <param name="id">联系人申请标识。</param>
    /// <returns>本次申请双方的账号标识。</returns>
    public async Task<long[]> ContactParticipants(long id)
    {
        var row=await store.Db.Queryable<ChatContactRequest>().Where(x=>x.Id==id && !x.IsDeleted && (x.OwnerUserId==store.Actor || x.RecipientId==store.Actor)).Select(x=>new{x.OwnerUserId,x.RecipientId}).FirstAsync();
        return row==null?[]:[row.OwnerUserId,row.RecipientId];
    }
    /// <summary>读取本账号待处理申请；屏蔽或停用账号不触发提醒，列表最多二十条。</summary>
    public async Task<API.Domains.Personal.Chat.Dtos.ContactNotificationsView> ContactNotifications()
    {
        var actor=store.Actor;
        var query=store.Db.Queryable<ChatContactRequest,User>((r,u)=>new JoinQueryInfos(JoinType.Inner,u.Id==r.OwnerUserId))
            .Where((r,u)=>!r.IsDeleted && r.RecipientId==actor && r.Status=="pending" && !u.IsDeleted && u.Enabled &&
                !SqlFunc.Subqueryable<ChatBlock>().Where(b=>!b.IsDeleted && (b.OwnerUserId==actor && b.TargetUserId==r.OwnerUserId || b.OwnerUserId==r.OwnerUserId && b.TargetUserId==actor)).Any());
        var total=await query.CountAsync();
        var rows=await query.OrderBy((r,u)=>r.UpdatedAt,OrderByType.Desc).OrderBy((r,u)=>r.Id,OrderByType.Desc).Select((r,u)=>new{r.Id,r.Version,u.DisplayName,u.UserName,r.CreatedAt,r.UpdatedAt}).Take(20).ToListAsync();
        return new(total,rows.Select(row=>new API.Domains.Personal.Chat.Dtos.PendingContactNotice(row.Id,row.Version,row.DisplayName,row.UserName,UtcTime.FromDatabase(row.UpdatedAt??row.CreatedAt))).ToArray());
    }
    /// <summary>聊天：分页读取联系人。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> Contacts(int page, int size)
    {
        AccountFeatureRepository.Page(page, size);
        var query = store.Db.Queryable<ChatContact>().Where(x => !x.IsDeleted && x.Active && (x.LowUserId == store.Actor || x.HighUserId == store.Actor));
        var contacts = await query.OrderBy(x => x.Id).ToPageListAsync(page, size);
        var requestQuery = store.Db.Queryable<ChatContactRequest>().Where(x => !x.IsDeleted && (x.OwnerUserId == store.Actor || x.RecipientId == store.Actor));
        var applications = await requestQuery.OrderBy(x => x.UpdatedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc).ToPageListAsync(page, size);
        var blockQuery = store.Own<ChatBlock>();
        var ownBlocks = await blockQuery.OrderBy(x => x.Id).ToPageListAsync(page, size);
        var targets = contacts.Select(x => x.LowUserId == store.Actor ? x.HighUserId : x.LowUserId)
            .Concat(applications.Select(x => x.OwnerUserId == store.Actor ? x.RecipientId : x.OwnerUserId))
            .Concat(ownBlocks.Select(x => x.TargetUserId)).Distinct().ToArray();
        // 每页批量读取公开账号与双向屏蔽状态 查询次数不随联系人数量增长
        var accounts = targets.Length == 0 ? new List<User>() : await store.Db.Queryable<User>().Where(x => targets.Contains(x.Id))
            .Select(x => new User { Id = x.Id, UserName = x.UserName, DisplayName = x.DisplayName, AvatarData = x.AvatarData, IsDeleted = x.IsDeleted }).ToListAsync();
        var users = accounts.ToDictionary(x => x.Id);
        var relations = targets.Length == 0 ? new List<ChatBlock>() : await store.Db.Queryable<ChatBlock>()
            .Where(x => x.OwnerUserId == store.Actor && targets.Contains(x.TargetUserId) || x.TargetUserId == store.Actor && targets.Contains(x.OwnerUserId))
            .ToListAsync();
        var blockedTargets = relations.Where(x => !x.IsDeleted).Select(x => x.OwnerUserId == store.Actor ? x.TargetUserId : x.OwnerUserId).ToHashSet();
        var blockVersions = relations.Where(x => x.OwnerUserId == store.Actor).ToDictionary(x => x.TargetUserId, x => x.Version);
        var items = new List<object>();
        foreach (var row in contacts)
        {
            var id = row.LowUserId == store.Actor ? row.HighUserId : row.LowUserId;
            if (users.TryGetValue(id, out var account) && !account.IsDeleted)
                items.Add(new { contact = new { row.Id, row.Version }, user = Public(account, row.LowUserId == store.Actor ? row.LowRemark : row.HighRemark), blocked = blockedTargets.Contains(id), blockVersion = blockVersions.GetValueOrDefault(id) });
        }
        var requests = new List<object>();
        foreach (var row in applications)
        {
            var id = row.OwnerUserId == store.Actor ? row.RecipientId : row.OwnerUserId;
            if (users.TryGetValue(id, out var account)) requests.Add(new { request = new { row.Id, row.Version, row.Status }, user = Public(account), incoming = row.RecipientId == store.Actor });
        }
        var blocks = new List<object>();
        foreach (var row in ownBlocks)
            if (users.TryGetValue(row.TargetUserId, out var account)) blocks.Add(new { block = new { row.Id, row.Version }, user = Public(account) });
        return new { items, total = await query.CountAsync(), requests, requestTotal = await requestQuery.CountAsync(), blocks, blockTotal = await blockQuery.CountAsync() };
    }
    /// <summary>联系人列表字段定义。</summary>
    public static readonly FieldDefinition[] ContactFields=[new("name","昵称","text",true,false),new("remark","备注名称","text",true,false),new("userName","登录账号","text",true,false),new("status","状态","text",true,false),new("createdAt","创建时间","date",true,false),new("incoming","收到的申请","boolean",true,false),new("blocked","已屏蔽","boolean",true,false)];
    /// <summary>聊天：分页筛选联系人。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    /// <param name="tab">联系人列表分类。</param>
    /// <param name="filters">筛选条件。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> ContactPage(int page,int size,string tab,string? filters,string? keyword=null)
    {
        AccountFeatureRepository.Page(page,size);
        var actor=store.Actor;
        ISugarQueryable<API.Domains.Personal.Chat.Dtos.ChatContactRow> query;
        if(tab=="contacts")
            query=ContactQuery();
        else if(tab=="requests")
            query=store.Db.Queryable<ChatContactRequest,User>((r,u)=>new JoinQueryInfos(JoinType.Inner,u.Id==SqlFunc.IIF(r.OwnerUserId==actor,r.RecipientId,r.OwnerUserId)))
                .Where((r,u)=>!r.IsDeleted&&(r.OwnerUserId==actor||r.RecipientId==actor)&&!u.IsDeleted)
                .Select((r,u)=>new API.Domains.Personal.Chat.Dtos.ChatContactRow{Id=r.Id,TargetUserId=u.Id,Name=u.DisplayName,Remark="",UserName=u.UserName,AvatarData=u.AvatarData,Status=r.Status,Blocked=false,OwnBlocked=false,BlockVersion=0,Incoming=r.RecipientId==actor,Version=r.Version,CreatedAt=r.CreatedAt}).MergeTable();
        else if(tab=="blocks")
            query=store.Db.Queryable<ChatBlock,User>((b,u)=>new JoinQueryInfos(JoinType.Inner,u.Id==b.TargetUserId))
                .Where((b,u)=>!b.IsDeleted&&b.OwnerUserId==actor&&!u.IsDeleted)
                .Select((b,u)=>new API.Domains.Personal.Chat.Dtos.ChatContactRow{Id=b.Id,TargetUserId=u.Id,Name=u.DisplayName,Remark="",UserName=u.UserName,AvatarData=u.AvatarData,Status="blocked",Incoming=false,Blocked=true,OwnBlocked=true,Version=b.Version,BlockVersion=b.Version,CreatedAt=b.CreatedAt}).MergeTable();
        else throw new BusinessException("查询参数无效");
        var search=AccountFeatureRepository.Text(keyword,100).ToLowerInvariant();
        if(search!="") query=query.Where(x=>x.Name.ToLower().Contains(search)||x.Remark.ToLower().Contains(search)||x.UserName.ToLower().Contains(search));
        var predicate=FieldCatalog.Predicate<API.Domains.Personal.Chat.Dtos.ChatContactRow>(filters,options,definitions:ContactFields);
        if(predicate!=null)query=query.Where(predicate);
        var total=await query.CountAsync();
        var items=await query.OrderBy(x=>x.CreatedAt,OrderByType.Desc).OrderBy(x=>x.Id,OrderByType.Desc).ToPageListAsync(page,size);
        var targets=items.Select(x=>x.TargetUserId).ToArray();
        var ownBlocks=targets.Length==0?new List<ChatBlock>():await store.Db.Queryable<ChatBlock>().Where(x=>x.OwnerUserId==actor&&targets.Contains(x.TargetUserId)).ToListAsync();
        foreach(var row in items){row.CreatedAt=UtcTime.FromDatabase(row.CreatedAt);row.BlockVersion=ownBlocks.FirstOrDefault(x=>x.TargetUserId==row.TargetUserId)?.Version??0;}
        return new {items,total,page,pageSize=size};
    }
    /// <summary>聊天：分页读取聊天会话。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    /// <param name="keyword">搜索关键字。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> Conversations(int page, int size, string? keyword = null)
    {
        AccountFeatureRepository.Page(page, size);
        var search=AccountFeatureRepository.Text(keyword,100).ToLowerInvariant();var actor=store.Actor;
        var query = store.Own<ChatMember>().Where(x => !x.Hidden)
            .Where(member => SqlFunc.Subqueryable<ChatConversation>().Where(c => c.Id == member.ConversationId && !c.IsDeleted
                && (c.LowUserId == actor || c.HighUserId == actor)).Any())
            .WhereIF(search!="",member=>SqlFunc.Subqueryable<ChatConversation>().Where(conversation=>conversation.Id==member.ConversationId&&!conversation.IsDeleted&&(conversation.LowUserId==actor||conversation.HighUserId==actor)
                &&(SqlFunc.Subqueryable<User>().Where(user=>user.Id==SqlFunc.IIF(conversation.LowUserId==actor,conversation.HighUserId,conversation.LowUserId)&&(user.DisplayName.ToLower().Contains(search)||user.UserName.ToLower().Contains(search))).Any()
                    ||SqlFunc.Subqueryable<ChatContact>().Where(contact=>!contact.IsDeleted&&contact.Active&&contact.LowUserId==conversation.LowUserId&&contact.HighUserId==conversation.HighUserId&&SqlFunc.IIF(contact.LowUserId==actor,contact.LowRemark,contact.HighRemark).ToLower().Contains(search)).Any())).Any());
        var members = await query.OrderBy(x => x.Pinned, OrderByType.Desc).OrderBy(x => x.LastMessageAt, OrderByType.Desc).OrderBy(x => x.Id).ToPageListAsync(page, size);
        var ids = members.Select(x => x.ConversationId).ToArray();
        // 仅加载当前页关联数据 摘要最多 120 字 完整消息仍从历史接口读取
        var conversations = ids.Length == 0 ? new List<ChatConversation>() : await store.Db.Queryable<ChatConversation>()
            .Where(x => ids.Contains(x.Id) && !x.IsDeleted && (x.LowUserId == actor || x.HighUserId == actor)).ToListAsync();
        var others = conversations.Select(x => x.LowUserId == actor ? x.HighUserId : x.LowUserId).Distinct().ToArray();
        var accounts = others.Length == 0 ? new List<User>() : await store.Db.Queryable<User>().Where(x => others.Contains(x.Id))
            .Select(x => new User { Id = x.Id, UserName = x.UserName, DisplayName = x.DisplayName, AvatarData = x.AvatarData }).ToListAsync();
        var users = accounts.ToDictionary(x => x.Id);
        var remarks = others.Length == 0 ? new Dictionary<long, (long Id, string Remark)>() : (await store.Db.Queryable<ChatContact>()
            .Where(x => !x.IsDeleted && x.Active && (x.LowUserId == actor && others.Contains(x.HighUserId) || x.HighUserId == actor && others.Contains(x.LowUserId)))
            .Select(x => new { x.Id, TargetUserId = SqlFunc.IIF(x.LowUserId == actor, x.HighUserId, x.LowUserId), Remark = SqlFunc.IIF(x.LowUserId == actor, x.LowRemark, x.HighRemark) }).ToListAsync())
            .ToDictionary(x => x.TargetUserId, x => (x.Id, x.Remark));
        var latest = ids.Length == 0 ? new List<ChatMessage>() : await store.Db.Queryable<ChatMessage>()
            .Where(message => ids.Contains(message.ConversationId) && !message.IsDeleted
                && !SqlFunc.Subqueryable<ChatMessage>().Where(later => later.ConversationId == message.ConversationId
                    && !later.IsDeleted && later.Sequence > message.Sequence).Any())
            .Select(message => new ChatMessage
            {
                Id = message.Id, Sequence = message.Sequence, ConversationId = message.ConversationId, CreatedAt = message.CreatedAt,
                Body = SqlFunc.IIF(message.Body == "" && SqlFunc.Subqueryable<ChatAttachment>()
                    .Where(a => a.MessageId == message.Id && a.ConversationId == message.ConversationId && !a.IsDeleted).Any(),
                    "[附件]", message.Body.Substring(0, 120))
            }).ToListAsync();
        var lastMessages = Utc(latest).ToDictionary(x => x.ConversationId);
        var unreadCounts = ids.Length == 0 ? new Dictionary<long, int>() : (await store.Db.Queryable<ChatMessage>()
            .Where(message => ids.Contains(message.ConversationId) && !message.IsDeleted && message.OwnerUserId != actor
                && SqlFunc.Subqueryable<ChatMember>().Where(member => member.OwnerUserId == actor && !member.IsDeleted
                    && member.ConversationId == message.ConversationId && member.ReadSequence < message.Sequence && member.ClearedSequence < message.Sequence).Any())
            .GroupBy(x => x.ConversationId).Select(x => new { x.ConversationId, Count = SqlFunc.AggregateCount(x.Id) }).ToListAsync())
            .ToDictionary(x => x.ConversationId, x => x.Count);
        var byId = conversations.ToDictionary(x => x.Id);
        var items = new List<object>();
        foreach (var member in members)
        {
            if (!byId.TryGetValue(member.ConversationId, out var conversation)) continue;
            users.TryGetValue(conversation.LowUserId == actor ? conversation.HighUserId : conversation.LowUserId, out var user);
            lastMessages.TryGetValue(conversation.Id, out var last);
            if (last != null && last.Sequence <= member.ClearedSequence) last = null;
            var contact = remarks.GetValueOrDefault(user?.Id ?? 0);
            items.Add(new { id = conversation.Id, contactId = contact.Id, member = new { member.Id, member.Version, member.Pinned, member.Hidden, member.ReadSequence },
                user = user == null ? null : Public(user, contact.Remark ?? ""), last = last == null ? null : new { last.Body, last.CreatedAt }, unread = unreadCounts.GetValueOrDefault(conversation.Id) });
        }
        return new { items, total = await query.CountAsync() };
    }
    /// <summary>聊天：统计未读消息总数。</summary>
    /// <returns>操作结果。</returns>
    public async Task<object> UnreadTotal()
    {
        var actor = store.Actor;
        // 在数据库中一次聚合 仍同时验证本人成员关系与有效会话
        var unread = await store.Db.Queryable<ChatMessage>()
            .Where(message => !message.IsDeleted && message.OwnerUserId != actor
                && SqlFunc.Subqueryable<ChatMember>().Where(member => !member.IsDeleted && member.OwnerUserId == actor
                    && member.ConversationId == message.ConversationId && member.ReadSequence < message.Sequence && member.ClearedSequence < message.Sequence).Any()
                && SqlFunc.Subqueryable<ChatConversation>().Where(conversation => !conversation.IsDeleted
                    && conversation.Id == message.ConversationId && (conversation.LowUserId == actor || conversation.HighUserId == actor)).Any())
            .CountAsync();
        return new { unread };
    }
    /// <summary>通过当前账号的联系人关系定位已有会话。</summary>
    /// <param name="contactId">联系人关系标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<long?> ContactConversation(long contactId)
    {
        var contact = await Contact(contactId);
        return await store.Db.Queryable<ChatConversation>().Where(x => !x.IsDeleted && x.LowUserId == contact.LowUserId && x.HighUserId == contact.HighUserId)
            .Select(x => (long?)x.Id).FirstAsync();
    }
    /// <summary>按当前账号清除边界及消息筛选条件读取历史。</summary>
    public async Task<object> Messages(long id, long before, long after, int size, string? filters = null, string? kind = null)
    {
        var (conversation, member) = await Participant(id);
        if (before < 0 || after < 0 || before > 0 && after > 0 || before > conversation.LastSequence || after > conversation.LastSequence || size is < 1 or > 100) throw new BusinessException("消息游标无效");
        var query = store.Db.Queryable<ChatMessage>().Where(x => !x.IsDeleted && x.ConversationId == id && x.Sequence > member.ClearedSequence)
            .WhereIF(before > 0, x => x.Sequence < before).WhereIF(after > 0, x => x.Sequence > after);
        if (kind is not (null or "" or "image" or "voice" or "file")) throw new BusinessException("消息类型无效");
        if (kind == "image") query = query.Where(m => SqlFunc.Subqueryable<ChatAttachment>().Where(a => !a.IsDeleted && a.ConversationId == id && a.MessageId == m.Id && a.ContentType.StartsWith("image/")).Any());
        if (kind == "voice") query = query.Where(m => SqlFunc.Subqueryable<ChatAttachment>().Where(a => !a.IsDeleted && a.ConversationId == id && a.MessageId == m.Id && a.ContentType.StartsWith("audio/") && a.FileName.StartsWith("聊天语音-")).Any());
        if (kind == "file") query = query.Where(m => SqlFunc.Subqueryable<ChatAttachment>().Where(a => !a.IsDeleted && a.ConversationId == id && a.MessageId == m.Id && !a.ContentType.StartsWith("image/") && !(a.ContentType.StartsWith("audio/") && a.FileName.StartsWith("聊天语音-"))).Any());
        var predicate=FieldCatalog.Predicate<ChatMessage>(filters,options,definitions:[new("body","消息内容","text",true,false),new("createdAt","发送时间","date",true,false)]);
        if(predicate != null) query=query.Where(predicate);
        var items = after > 0 ? await query.OrderBy(x => x.Sequence).Take(size).ToListAsync() : await query.OrderBy(x => x.Sequence, OrderByType.Desc).Take(size).ToListAsync();
        var ids=items.Select(x=>x.Id).ToArray();
        var attachments=ids.Length==0?new List<ChatAttachment>():await store.Db.Queryable<ChatAttachment>().Where(x=>x.ConversationId==id && x.MessageId!=null && ids.Contains(x.MessageId.Value) && !x.IsDeleted).ToListAsync();
        foreach(var row in items) row.Attachment=attachments.FirstOrDefault(x=>x.MessageId==row.Id);
        return new { items = items.OrderBy(x => x.Sequence).Select(API.Domains.Personal.Chat.Dtos.ChatMessageView.From), lastSequence = conversation.LastSequence, clearedSequence = member.ClearedSequence, hasMore = items.Count == size };
    }
}
