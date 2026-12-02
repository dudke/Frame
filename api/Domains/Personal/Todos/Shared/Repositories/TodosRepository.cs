using static API.Domains.Personal.Repositories.AccountFeatureRepository;
using API.Domains.Personal.Repositories;
using API.Domains.Personal.Todos.Entities;
using API.Domains.Personal.Todos.Dtos;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Personal.Todos.Repositories;
/// <summary>待办数据访问</summary>
/// <param name="store">个人功能数据仓储。</param>
/// <param name="options">运行配置。</param>
public sealed class TodosRepository(AccountFeatureRepository store, FrameworkOptions options)
{
    /// <summary>个人功能数据仓储。</summary>
    public AccountFeatureRepository Store => store;
    // 成员变更、任务写入和提醒投递使用同一事务锁，避免撤权与写入交错。
    public const string WriteLock = "todos:write";

    private ISugarQueryable<TodoList> VisibleLists()
    {
        var actor = store.Actor;
        return store.Db.Queryable<TodoList>().Where(x => !x.IsDeleted && (x.OwnerUserId == actor ||
            x.IsShared && SqlFunc.Subqueryable<TodoListMember>()
                .Where(m => m.ListId == x.Id && m.OwnerUserId == x.OwnerUserId && m.UserId == actor && !m.IsDeleted && m.Status == "active").Any()));
    }

    private ISugarQueryable<TodoTask> VisibleTasks()
    {
        var actor = store.Actor;
        return store.Db.Queryable<TodoTask>().Where(x => !x.IsDeleted && (x.OwnerUserId == actor ||
            SqlFunc.Subqueryable<TodoListMember>().Where(m => m.ListId == x.ListId && m.OwnerUserId == x.OwnerUserId && m.UserId == actor && !m.IsDeleted && m.Status == "active").Any()));
    }

    private ISugarQueryable<TodoHistory> VisibleHistory()
    {
        var actor = store.Actor;
        return store.Db.Queryable<TodoHistory>().Where(x => !x.IsDeleted && (x.OwnerUserId == actor ||
            SqlFunc.Subqueryable<TodoListMember>().Where(m => m.ListId == x.SharedListId && m.OwnerUserId == x.OwnerUserId && m.UserId == actor && !m.IsDeleted && m.Status == "active").Any()));
    }

    public async Task<TodoList> GetList(long id) =>
        Utc(await VisibleLists().Where(x => x.Id == id).FirstAsync()) ?? throw new BusinessException("清单不存在或无权访问", HttpStatusCode.NotFound);

    public async Task<TodoList> GetSharedCandidate(long id) =>
        Utc(await store.Db.Queryable<TodoList>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync())
        ?? throw new BusinessException("共享清单不可用", HttpStatusCode.NotFound);

    public async Task<TodoTask> GetTask(long id) =>
        Utc(await VisibleTasks().Where(x => x.Id == id).FirstAsync()) ?? throw new BusinessException("待办不存在或无权访问", HttpStatusCode.NotFound);

    public ISugarQueryable<TodoSubtask> Children(TodoTask task) =>
        store.Db.Queryable<TodoSubtask>().Where(x => x.TaskId == task.Id && x.OwnerUserId == task.OwnerUserId && !x.IsDeleted);

    public ISugarQueryable<TodoAttachment> Attachments(TodoTask task) =>
        store.Db.Queryable<TodoAttachment>().Where(x => x.TaskId == task.Id && x.OwnerUserId == task.OwnerUserId && !x.IsDeleted);

    /// <summary>待办任务字段定义。</summary>
    public static readonly FieldDefinition[] TaskFields = [new("title","标题","text",true,false),new("notes","备注","text",true,false),new("priority","优先级","number",true,false),new("status","状态","text",true,false),new("archived","已归档","boolean",true,false),new("dueAt","截止时间","date",true,false),new("remindAt","提醒时间","date",true,false),new("createdAt","创建时间","date",true,false)];
    /// <summary>待办清单字段定义。</summary>
    public static readonly FieldDefinition[] ListFields = [new("name","名称","text",true,false),new("sort","排序","number",true,false),new("createdAt","创建时间","date",true,false)];
    /// <summary>待办历史字段定义。</summary>
    public static readonly FieldDefinition[] HistoryFields = [new("title","标题","text",true,false),new("listName","所属清单","text",true,false),new("action","操作","text",true,false),new("priority","优先级","number",true,false),new("createdAt","操作时间","date",true,false),new("completedAt","完成时间","date",true,false)];
    /// <summary>待办：分页查询待办清单。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    /// <param name="filters">筛选条件。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> ListPage(int page,int size,string? filters)
    {
        AccountFeatureRepository.Page(page,size);
        var query=VisibleLists();
        var predicate=FieldCatalog.Predicate<TodoList>(filters,options,definitions:ListFields);
        if(predicate != null) query=query.Where(predicate);
        var items = await query.OrderBy(x => x.Sort).OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.Name, x.Sort, x.Version, x.CreatedAt, x.IsShared, x.OwnerUserId }).ToPageListAsync(page, size);
        return new { items = items.Select(x => new TodoListView(x.Id, x.Name, x.Sort, x.Version, UtcTime.FromDatabase(x.CreatedAt), x.IsShared, x.OwnerUserId == store.Actor)), total = await query.CountAsync() };
    }
    private static DateTime DayBoundary(DateTime date, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(date, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
        return zone.IsAmbiguousTime(local)
            ? new DateTimeOffset(local, zone.GetAmbiguousTimeOffsets(local).Max()).UtcDateTime
            : TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }
    /// <summary>待办：按条件查询待办任务。</summary>
    /// <param name="q">待办查询条件。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> Tasks(TodoQuery q)
    {
        AccountFeatureRepository.Page(q.Page, q.PageSize);
        var keyword = AccountFeatureRepository.Text(q.Keyword, 200);
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById(q.TimeZone); } catch { throw new BusinessException("时区无效"); }
        var now = DateTime.UtcNow;
        var soonUntil = now.AddHours(24);
        var overdueSince = now.AddDays(-7);
        var today = TimeZoneInfo.ConvertTimeFromUtc(now, zone).Date;
        var start = DayBoundary(today, zone);
        var end = DayBoundary(today.AddDays(q.Quick == "week" ? 7 : 1), zone);
        if (q.Quick is not ("all" or "today" or "week" or "overdue" or "due-soon" or "overdue-week") || q.Priority is < 0 or > 3 || q.Status is not (null or "" or "open" or "completed")) throw new BusinessException("查询参数无效");
        var predicate=FieldCatalog.Predicate<TodoTask>(q.Filters,options,definitions:TaskFields);
        var archiveFilter=!string.IsNullOrWhiteSpace(q.Filters) && (System.Text.Json.JsonSerializer.Deserialize<FieldFilter[]>(q.Filters,new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))??[]).Any(x=>x.Field.Equals("archived",StringComparison.OrdinalIgnoreCase));
        var rows = VisibleTasks().WhereIF(!archiveFilter && !q.IncludeArchived, x => x.Archived == q.Archived)
            .WhereIF(keyword != "", x => x.Title.Contains(keyword) || x.Notes.Contains(keyword))
            .WhereIF(q.ListId != null, x => x.ListId == q.ListId)
            .WhereIF(q.PinnedOnly, x => x.IsPinned)
            .WhereIF(q.Priority != null, x => x.Priority == q.Priority)
            .WhereIF(!string.IsNullOrEmpty(q.Status), x => x.Status == q.Status)
            .WhereIF(q.Quick is "due-soon" or "overdue-week", x => x.Status == "open" && !x.Archived)
            .WhereIF(q.Quick == "due-soon", x => x.DueAt >= now && x.DueAt <= soonUntil)
            .WhereIF(q.Quick == "overdue-week", x => x.DueAt >= overdueSince && x.DueAt < now)
            .WhereIF(q.Quick == "overdue", x => x.DueAt != null && x.DueAt < now && x.Status == "open")
            .WhereIF(q.Quick == "today" || q.Quick == "week", x => x.DueAt != null && x.DueAt >= start && x.DueAt < end);
        if(predicate != null) rows=rows.Where(predicate);
        var total = await rows.CountAsync();
        if (q.IncludeArchived) rows = rows.OrderBy(x => x.Archived);
        var items = await rows.OrderBy(x => x.IsPinned, OrderByType.Desc).OrderBy(x => x.Priority, OrderByType.Desc).OrderBy(x => x.DueAt).OrderBy(x => x.Id)
            .Select(x => new TodoTask { Id = x.Id, Title = x.Title, Notes = x.Notes.Substring(0, 160), ListId = x.ListId,
                Priority = x.Priority, StartAt = x.StartAt, DueAt = x.DueAt, RemindAt = x.RemindAt, Status = x.Status, Archived = x.Archived, IsPinned = x.IsPinned,
                Version = x.Version, CompletedAt = x.CompletedAt, CreatedAt = x.CreatedAt }).ToPageListAsync(q.Page, q.PageSize);
        return new { items = Utc(items).Select(TodoTaskView.From), total };
    }
    /// <summary>待办：读取详情。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> Detail(long id)
    {
        var task = await GetTask(id);
        var children = await Children(task).OrderBy(x => x.Sort)
            .Select(x => new { x.Id, x.Title, x.Completed }).ToListAsync();
        var attachments = await Attachments(task).OrderBy(x => x.Id).Select(x => new { x.Id, x.FileName, x.Length }).ToListAsync();
        return new { task = TodoTaskView.From(task), children, attachments };
    }
    /// <summary>待办：读取待办清单。</summary>
    /// <returns>操作结果。</returns>
    public async Task<List<TodoListView>> Lists() => (await VisibleLists().OrderBy(x => x.Sort).OrderBy(x => x.Id)
        .Select(x => new { x.Id, x.Name, x.Sort, x.Version, x.CreatedAt, x.IsShared, x.OwnerUserId }).ToListAsync())
        .Select(x => new TodoListView(x.Id, x.Name, x.Sort, x.Version, UtcTime.FromDatabase(x.CreatedAt), x.IsShared, x.OwnerUserId == store.Actor)).ToList();
    /// <summary>待办：分页读取历史记录。</summary>
    /// <param name="page">页码。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="filters">筛选条件。</param>
    /// <param name="overdueCompleted">只查询超过截止时间完成的记录。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> History(int page, int pageSize, string? filters = null, bool overdueCompleted = false)
    {
        AccountFeatureRepository.Page(page, pageSize);
        var query = VisibleHistory().Where(x => x.Action == "complete" || x.Action == "reopen")
            .WhereIF(overdueCompleted, x => x.Action == "complete" && x.CompletedAt != null && x.DueAt != null && x.CompletedAt > x.DueAt);
        var predicate=FieldCatalog.Predicate<TodoHistory>(filters,options,definitions:HistoryFields);
        if(predicate != null) query=query.Where(predicate);
        var items = await query.OrderBy(x => x.CreatedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc)
            .Select(x => new TodoHistory { Id = x.Id, TaskId = x.TaskId, Action = x.Action, Title = x.Title, Notes = x.Notes.Substring(0, 160),
                Status = x.Status, CreatedAt = x.CreatedAt, CompletedAt = x.CompletedAt, ListName = x.ListName, Priority = x.Priority,
                DueAt = x.DueAt, RemindAt = x.RemindAt, Archived = x.Archived }).ToPageListAsync(page, pageSize);
        return new { items = Utc(items).Select(TodoHistoryView.From), total = await query.CountAsync() };
    }
    /// <summary>待办：分页读取提醒。</summary>
    /// <param name="page">页码。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> Reminders(int page, int pageSize)
    {
        AccountFeatureRepository.Page(page, pageSize);
        var query = store.Own<TodoReminder>().Where(x => x.State == "delivered");
        return new { items = Utc(await query.OrderBy(x => x.DeliveredAt, OrderByType.Desc).ToPageListAsync(page, pageSize)), total = await query.CountAsync(), unread = await query.Where(x => x.ReadAt == null).CountAsync() };
    }
    /// <summary>待办：按任务版本安排提醒。</summary>
    /// <param name="task">待办任务记录。</param>
    public async Task Schedule(TodoTask task)
    {
        await store.Db.Updateable<TodoReminder>().SetColumns(x => new TodoReminder { State = "cancelled", UpdatedAt = DateTime.UtcNow, UpdateByUserId = store.Actor })
            .Where(x => x.OwnerUserId == task.OwnerUserId && x.TaskId == task.Id && x.State == "pending").ExecuteCommandAsync();
        if (!task.IsDeleted && !task.Archived && task.Status == "open" && task.RemindAt != null)
        {
            var scheduled = task.RemindAt.Value;
            // 改标题 移清单 归档后再恢复 不重复投递已送达的同一提醒时刻
            if (await store.Db.Queryable<TodoReminder>().Where(x => x.OwnerUserId == task.OwnerUserId && x.TaskId == task.Id && x.ScheduledAt == scheduled && x.State == "delivered").AnyAsync()) return;
            await store.Insert(new TodoReminder { OwnerUserId = task.OwnerUserId, TaskId = task.Id, TaskVersion = task.Version, Title = task.Title, NextAttemptAt = scheduled, ScheduledAt = scheduled });
        }
    }
    /// <summary>待办：读取历史快照详情。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> HistoryDetail(long id)
    {
        var history = Utc(await VisibleHistory().Where(x => x.Id == id).FirstAsync())
            ?? throw new BusinessException("记录不存在或无权访问", HttpStatusCode.NotFound);
        return new { history, children = Utc(await store.Db.Queryable<TodoHistoryChild>().Where(x => x.HistoryId == id && x.OwnerUserId == history.OwnerUserId && !x.IsDeleted).OrderBy(x => x.Sort).ToListAsync()) };
    }
    /// <summary>待办：保存业务历史快照。</summary>
    /// <param name="task">待办任务记录。</param>
    /// <param name="action">操作类型。</param>
    public async Task Record(TodoTask task, string action)
    {
        var list = task.ListId == null ? null : await store.Db.Queryable<TodoList>().Where(x => x.Id == task.ListId && x.OwnerUserId == task.OwnerUserId).FirstAsync();
        var history = new TodoHistory { OwnerUserId = task.OwnerUserId, TaskId = task.Id, Title = task.Title, Notes = task.Notes, Status = task.Status, CompletedAt = task.CompletedAt, Action = action,
            SharedListId = list?.IsShared == true ? list.Id : null, ListName = list?.Name ?? "", Priority = task.Priority, StartAt = task.StartAt, DueAt = task.DueAt, RemindAt = task.RemindAt, Archived = task.Archived };
        await store.Insert(history);
        foreach (var child in await Children(task).ToListAsync())
            await store.Insert(new TodoHistoryChild { OwnerUserId = task.OwnerUserId, HistoryId = history.Id, Title = child.Title, Completed = child.Completed, Sort = child.Sort });
    }
}
