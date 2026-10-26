using static API.Domains.Personal.Repositories.AccountFeatureRepository;
using API.Domains.Personal.Repositories;
using API.Domains.Personal.Todos.Entities;
using API.Domains.Personal.Todos.Dtos;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Personal.Todos.Repositories;
public sealed class TodosRepository(AccountFeatureRepository store, FrameworkOptions options)
{
    public AccountFeatureRepository Store => store;
    public static readonly FieldDefinition[] TaskFields = [new("title","标题","text",true,false),new("notes","备注","text",true,false),new("priority","优先级","number",true,false),new("status","状态","text",true,false),new("archived","已归档","boolean",true,false),new("dueAt","截止时间","date",true,false),new("remindAt","提醒时间","date",true,false),new("createdAt","创建时间","date",true,false)];
    public static readonly FieldDefinition[] ListFields = [new("name","名称","text",true,false),new("sort","排序","number",true,false),new("createdAt","创建时间","date",true,false)];
    public static readonly FieldDefinition[] HistoryFields = [new("title","标题","text",true,false),new("listName","所属清单","text",true,false),new("action","操作","text",true,false),new("priority","优先级","number",true,false),new("createdAt","操作时间","date",true,false),new("completedAt","完成时间","date",true,false)];
    public async Task<object> ListPage(int page,int size,string? filters)
    {
        AccountFeatureRepository.Page(page,size);
        var query=store.Own<TodoList>();
        var predicate=FieldCatalog.Predicate<TodoList>(filters,options,definitions:ListFields);
        if(predicate != null) query=query.Where(predicate);
        return new {items=Utc(await query.OrderBy(x=>x.Sort).OrderBy(x=>x.Id).ToPageListAsync(page,size)),total=await query.CountAsync()};
    }
    private static DateTime DayBoundary(DateTime date, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(date, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
        return zone.IsAmbiguousTime(local)
            ? new DateTimeOffset(local, zone.GetAmbiguousTimeOffsets(local).Max()).UtcDateTime
            : TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }
    public async Task<object> Tasks(TodoQuery q)
    {
        AccountFeatureRepository.Page(q.Page, q.PageSize);
        var keyword = AccountFeatureRepository.Text(q.Keyword, 200);
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById(q.TimeZone); } catch { throw new BusinessException("时区无效"); }
        var now = DateTime.UtcNow;
        var today = TimeZoneInfo.ConvertTimeFromUtc(now, zone).Date;
        var start = DayBoundary(today, zone);
        var end = DayBoundary(today.AddDays(q.Quick == "week" ? 7 : 1), zone);
        if (q.Quick is not ("all" or "today" or "week" or "overdue") || q.Priority is < 0 or > 3 || q.Status is not (null or "" or "open" or "completed")) throw new BusinessException("查询参数无效");
        var predicate=FieldCatalog.Predicate<TodoTask>(q.Filters,options,definitions:TaskFields);
        var archiveFilter=!string.IsNullOrWhiteSpace(q.Filters) && (System.Text.Json.JsonSerializer.Deserialize<FieldFilter[]>(q.Filters,new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))??[]).Any(x=>x.Field.Equals("archived",StringComparison.OrdinalIgnoreCase));
        var rows = store.Own<TodoTask>().WhereIF(!archiveFilter,x => x.Archived == q.Archived)
            .WhereIF(keyword != "", x => x.Title.Contains(keyword) || x.Notes.Contains(keyword))
            .WhereIF(q.ListId != null, x => x.ListId == q.ListId)
            .WhereIF(q.Priority != null, x => x.Priority == q.Priority)
            .WhereIF(!string.IsNullOrEmpty(q.Status), x => x.Status == q.Status)
            .WhereIF(q.Quick == "overdue", x => x.DueAt != null && x.DueAt < now && x.Status == "open")
            .WhereIF(q.Quick == "today" || q.Quick == "week", x => x.DueAt != null && x.DueAt >= start && x.DueAt < end);
        if(predicate != null) rows=rows.Where(predicate);
        var total = await rows.CountAsync();
        return new { items = Utc(await rows.OrderBy(x => x.Priority, OrderByType.Desc).OrderBy(x => x.DueAt).OrderBy(x => x.Id).ToPageListAsync(q.Page, q.PageSize)), total };
    }
    public async Task<object> Detail(long id)
    {
        var task = await store.Get<TodoTask>(id);
        return new { task, children = Utc(await store.Own<TodoSubtask>().Where(x => x.TaskId == id).OrderBy(x => x.Sort).ToListAsync()) };
    }
    public async Task<List<TodoList>> Lists() => Utc(await store.Own<TodoList>().OrderBy(x => x.Sort).OrderBy(x => x.Id).ToListAsync());
    public async Task<object> History(int page, int pageSize, string? filters = null)
    {
        AccountFeatureRepository.Page(page, pageSize);
        var query = store.Own<TodoHistory>().Where(x => x.Action == "complete" || x.Action == "reopen");
        var predicate=FieldCatalog.Predicate<TodoHistory>(filters,options,definitions:HistoryFields);
        if(predicate != null) query=query.Where(predicate);
        return new { items = Utc(await query.OrderBy(x => x.CreatedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc).ToPageListAsync(page, pageSize)), total = await query.CountAsync() };
    }
    public async Task<object> Reminders(int page, int pageSize)
    {
        AccountFeatureRepository.Page(page, pageSize);
        var query = store.Own<TodoReminder>().Where(x => x.State == "delivered");
        return new { items = Utc(await query.OrderBy(x => x.DeliveredAt, OrderByType.Desc).ToPageListAsync(page, pageSize)), total = await query.CountAsync(), unread = await query.Where(x => x.ReadAt == null).CountAsync() };
    }
    public async Task Schedule(TodoTask task)
    {
        await store.Db.Updateable<TodoReminder>().SetColumns(x => new TodoReminder { State = "cancelled", UpdatedAt = DateTime.UtcNow, UpdateByUserId = store.Actor })
            .Where(x => x.OwnerUserId == store.Actor && x.TaskId == task.Id && x.State == "pending").ExecuteCommandAsync();
        if (!task.IsDeleted && !task.Archived && task.Status == "open" && task.RemindAt != null)
        {
            var scheduled = task.RemindAt.Value;
            // 改标题、移清单、归档后再恢复，不重复投递已送达的同一提醒时刻。
            if (await store.Db.Queryable<TodoReminder>().Where(x => x.OwnerUserId == store.Actor && x.TaskId == task.Id && x.ScheduledAt == scheduled && x.State == "delivered").AnyAsync()) return;
            await store.Insert(new TodoReminder { OwnerUserId = store.Actor, TaskId = task.Id, TaskVersion = task.Version, Title = task.Title, NextAttemptAt = scheduled, ScheduledAt = scheduled });
        }
    }
    public async Task<object> HistoryDetail(long id)
    {
        var history = await store.Get<TodoHistory>(id);
        return new { history, children = Utc(await store.Own<TodoHistoryChild>().Where(x => x.HistoryId == id).OrderBy(x => x.Sort).ToListAsync()) };
    }
    public async Task Record(TodoTask task, string action)
    {
        var list = task.ListId == null ? null : await store.Db.Queryable<TodoList>().Where(x => x.Id == task.ListId && x.OwnerUserId == store.Actor).FirstAsync();
        var history = new TodoHistory { OwnerUserId = store.Actor, TaskId = task.Id, Title = task.Title, Notes = task.Notes, Status = task.Status, CompletedAt = task.CompletedAt, Action = action,
            ListName = list?.Name ?? "", Priority = task.Priority, DueAt = task.DueAt, RemindAt = task.RemindAt, Archived = task.Archived };
        await store.Insert(history);
        foreach (var child in await store.Own<TodoSubtask>().Where(x => x.TaskId == task.Id).ToListAsync())
            await store.Insert(new TodoHistoryChild { OwnerUserId = store.Actor, HistoryId = history.Id, Title = child.Title, Completed = child.Completed, Sort = child.Sort });
    }
}
