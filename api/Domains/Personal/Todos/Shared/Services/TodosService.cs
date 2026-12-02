using API.Authentication.Services;
using API.Domains.Personal.Repositories;
using API.Domains.Personal.Todos.Repositories;
using API.Domains.Personal.Todos.Entities;
using API.Domains.Personal.Todos.Dtos;
using API.Tools.Common;
using System.Security.Cryptography;
using System.Text.Json;
namespace API.Domains.Personal.Todos.Services;
/// <summary>待办业务服务</summary>
/// <param name="repository">数据仓储。</param>
/// <param name="current">当前用户。</param>
/// <param name="storage">个人及共享附件存储。</param>
/// <param name="limits">上传限制。</param>
/// <param name="logger">附件清理诊断。</param>
public sealed class TodosService(TodosRepository repository, CurrentUser current, PersonalFileRepository storage,
    FrameworkOptions limits, ILogger<TodosService> logger)
{
    private const int AttachmentLimit = 9;
    private static readonly JsonSerializerOptions CaptureJson = new(JsonSerializerDefaults.Web);
    private AccountFeatureRepository Store => repository.Store;
    /// <summary>待办：按条件查询待办任务。</summary>
    /// <param name="q">待办查询条件。</param>
    /// <returns>操作结果。</returns>
    public Task<object> Tasks(TodoQuery q) => repository.Tasks(q);
    /// <summary>待办：读取详情。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public Task<object> Detail(long id) => repository.Detail(id);
    /// <summary>待办：读取待办清单。</summary>
    /// <returns>操作结果。</returns>
    public Task<List<TodoListView>> Lists() => repository.Lists();
    /// <summary>待办：分页读取历史记录。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    /// <param name="filters">筛选条件。</param>
    /// <param name="overdueCompleted">只查询超过截止时间完成的记录。</param>
    /// <returns>操作结果。</returns>
    public Task<object> History(int page, int size, string? filters = null, bool overdueCompleted = false) =>
        repository.History(page, size, filters, overdueCompleted);
    /// <summary>待办：分页查询待办清单。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    /// <param name="filters">筛选条件。</param>
    /// <returns>操作结果。</returns>
    public Task<object> ListPage(int page,int size,string? filters) => repository.ListPage(page,size,filters);
    /// <summary>待办：读取历史快照详情。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public Task<object> HistoryDetail(long id) => repository.HistoryDetail(id);
    /// <summary>待办：分页读取提醒。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    /// <returns>操作结果。</returns>
    public Task<object> Reminders(int page, int size) => repository.Reminders(page, size);
    private Task<T> Write<T>(Func<Task<T>> write) => Store.Transaction(TodosRepository.WriteLock, write);
    /// <summary>待办：保存数据。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public Task<long> Save(long id, TodoTaskInput input) => SaveTask(id, input, [], input, [], CancellationToken.None);

    public async Task<long> SaveWithAttachments(long id, TodoAttachmentInput capture, CancellationToken token)
    {
        await current.RequireAsync(id == 0 ? "todos-tasks:create" : "todos-tasks:update");
        TodoTaskInput input;
        try { input = JsonSerializer.Deserialize<TodoTaskInput>(capture.Payload, CaptureJson) ?? throw new JsonException(); }
        catch (JsonException) { throw new BusinessException("待办录入内容无效"); }

        if (capture.Files.Count > AttachmentLimit || capture.Files.Any(x => x.Length <= 0 || x.Length > limits.MaxUploadBytes)
            || capture.Files.Sum(x => x.Length) > limits.MaxUploadBytes)
            throw new BusinessException("附件为空或超过数量及大小限制");

        var fingerprints = new List<string>();
        foreach (var file in capture.Files)
        {
            await using var stream = file.OpenReadStream();
            fingerprints.Add(file.FileName + ":" + Convert.ToHexString(await SHA256.HashDataAsync(stream, token)));
        }
        var storedKeys = new List<string>();
        try
        {
            var fingerprint = capture.Files.Count == 0 ? (object)input : new { input, files = fingerprints };
            return await SaveTask(id, input, capture.Files, fingerprint, storedKeys, token);
        }
        catch
        {
            foreach (var key in storedKeys)
            {
                try { await storage.DeleteAsync(key, CancellationToken.None); }
                catch (Exception error) { logger.LogError(error, "待办失败附件清理失败"); }
            }
            throw;
        }
    }

    public async Task<(Stream Stream, string Name)> DownloadAttachment(long id, long attachmentId, CancellationToken token)
    {
        var task = await repository.GetTask(id);
        var file = await repository.Attachments(task).Where(x => x.Id == attachmentId).FirstAsync()
            ?? throw new BusinessException("附件不存在", HttpStatusCode.NotFound);
        return (await storage.OpenReadAsync(file.StorageKey, token), file.FileName);
    }

    private Task<long> SaveTask(long id, TodoTaskInput input, IReadOnlyList<IFormFile> files, object fingerprint,
        List<string> storedKeys, CancellationToken token) => Write(async () =>
    {
        await current.RequireAsync(id == 0 ? "todos-tasks:create" : "todos-tasks:update");
        return await Store.Command(input.ClientRequestId, "todos-tasks:save:" + id, fingerprint, async () =>
        {
            var row = id == 0 ? new TodoTask { OwnerUserId = Store.Actor } : await repository.GetTask(id);
            if (id != 0) AccountFeatureRepository.Check(row, input.Version);
            row.Title = AccountFeatureRepository.Text(input.Title, 200, true); row.Notes = AccountFeatureRepository.Text(input.Notes, 10000);
            if (input.Priority is < 0 or > 3 || input.Children == null || input.Children.Length > 50 || input.Children.Any(x => x is null)
                || input.StartAt is DateTime start && start.Kind != DateTimeKind.Utc
                || input.DueAt is DateTime due && due.Kind != DateTimeKind.Utc || input.RemindAt is DateTime reminder && reminder.Kind != DateTimeKind.Utc)
                throw new BusinessException("待办字段无效");
            var target = input.ListId is long listId ? await repository.GetList(listId) : null;
            if (id != 0 && row.ListId != input.ListId)
            {
                var source = row.ListId is long previous ? await repository.GetList(previous) : null;
                if (source?.IsShared == true || target?.IsShared == true)
                    throw new BusinessException("不能将已有待办移入或移出共享清单");
            }
            if (id == 0 && target != null) row.OwnerUserId = target.OwnerUserId;
            row.StartAt = input.StartAt ?? row.StartAt;
            if (id == 0 && row.StartAt == null) row.StartAt = DateTime.UtcNow;
            row.ListId = input.ListId; row.Priority = input.Priority; row.DueAt = input.DueAt; row.RemindAt = input.RemindAt;
            if (id == 0) await Store.Insert(row); else await Store.Save(row);
            var existing = await repository.Children(row).ToListAsync();
            var ids = input.Children.Where(x => x.Id != 0).Select(x => x.Id).ToArray();
            if (ids.Distinct().Count() != ids.Length || ids.Any(key => !existing.Any(x => x.Id == key))) throw new BusinessException("子任务无效");
            foreach (var removed in existing.Where(x => !ids.Contains(x.Id))) { removed.IsDeleted = true; await Store.Save(removed); }
            for (var i = 0; i < input.Children.Length; i++)
            {
                var item = input.Children[i]; var child = item.Id == 0 ? new TodoSubtask { OwnerUserId = row.OwnerUserId, TaskId = row.Id } : existing.Single(x => x.Id == item.Id);
                child.Title = AccountFeatureRepository.Text(item.Title, 200, true); child.Completed = row.Status == "completed" || item.Completed; child.Sort = i;
                if (item.Id == 0) await Store.Insert(child); else await Store.Save(child);
            }
            await SaveAttachments(row, input.RemovedAttachmentIds ?? [], files, storedKeys, token);
            await repository.Record(row, id == 0 ? "create" : "update"); await repository.Schedule(row); return row.Id;
        });
    });
    private async Task SaveAttachments(TodoTask row, long[] removedIds, IReadOnlyList<IFormFile> files,
        List<string> storedKeys, CancellationToken token)
    {
        if (removedIds.Length == 0 && files.Count == 0) return;
        var existing = await repository.Attachments(row).ToListAsync();
        var removed = removedIds.ToHashSet();
        if (removed.Count > AttachmentLimit || removed.Any(id => existing.All(x => x.Id != id)))
            throw new BusinessException("待办附件无效");
        if (existing.Count - removed.Count + files.Count > AttachmentLimit)
            throw new BusinessException("每条待办最多保留 9 个附件");

        foreach (var file in files)
        {
            var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
            if (string.IsNullOrWhiteSpace(name) || name.Length > 260 || name.Any(char.IsControl))
                throw new BusinessException("文件名无效");
            await using var stream = file.OpenReadStream();
            var stored = await storage.SaveAsync(stream, name, token);
            storedKeys.Add(stored.Key);
            if (stored.Length == 0) throw new BusinessException("文件不能为空");
            await Store.Insert(new TodoAttachment
            {
                TaskId = row.Id, OwnerUserId = row.OwnerUserId, FileName = name, StorageKey = stored.Key, Length = stored.Length
            });
        }
        foreach (var file in existing.Where(x => removed.Contains(x.Id)))
        {
            file.IsDeleted = true;
            await Store.Save(file);
        }
    }

    /// <summary>待办：执行待办状态变更。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public Task<long> Action(long id, TodoActionInput input) => Write(async () =>
    {
        if (input.Action is not ("complete" or "reopen" or "archive" or "unarchive" or "delete" or "pin" or "unpin")) throw new BusinessException("待办操作无效");
        await current.RequireAsync("todos-tasks:" + (input.Action == "unarchive" ? "archive" : input.Action is "pin" or "unpin" ? "update" : input.Action));
        return await Store.Command(input.ClientRequestId, "todos-tasks:" + input.Action + ":" + id, input, async () =>
        {
            var row = await repository.GetTask(id); AccountFeatureRepository.Check(row, input.Version);
            if (input.Action == "complete") { if (row.Status != "open") throw new BusinessException("待办状态已改变"); row.Status = "completed"; row.CompletedAt = DateTime.UtcNow; }
            if (input.Action == "reopen") { if (row.Status != "completed") throw new BusinessException("待办状态已改变"); row.Status = "open"; row.CompletedAt = null; }
            if (input.Action is "archive" or "unarchive") row.Archived = input.Action == "archive";
            if (input.Action is "pin" or "unpin") row.IsPinned = input.Action == "pin";
            if (input.Action == "delete")
            {
                row.IsDeleted = true;
                foreach (var file in await repository.Attachments(row).ToListAsync())
                {
                    file.IsDeleted = true;
                    await Store.Save(file);
                }
            }
            if (input.Action is "complete" or "delete") foreach (var child in await repository.Children(row).ToListAsync())
            { if (input.Action == "delete") child.IsDeleted = true; else child.Completed = true; await Store.Save(child); }
            await Store.Save(row); await repository.Record(row, input.Action); await repository.Schedule(row); return id;
        });
    });
    /// <summary>待办：保存待办清单。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public Task<long> SaveList(long id, TodoListInput input) => Write(async () =>
    {
        await current.RequireAsync(id == 0 ? "todos-lists:create" : "todos-lists:update");
        return await Store.Command(input.ClientRequestId, "todos-lists:save:" + id, input, async () =>
        {
            var row = id == 0 ? new TodoList { OwnerUserId = Store.Actor } : await Store.Get<TodoList>(id);
            if (id != 0) AccountFeatureRepository.Check(row, input.Version);
            row.Name = AccountFeatureRepository.Text(input.Name, 100, true); row.Sort = input.Sort;
            if (id == 0) await Store.Insert(row); else await Store.Save(row); return row.Id;
        });
    });
    /// <summary>待办：删除待办清单。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public Task<long> DeleteList(long id, TodoListDelete input) => Write(async () => await Store.Command(input.ClientRequestId, "todos-lists:delete:" + id, input, async () =>
    {
        var row = await Store.Get<TodoList>(id); AccountFeatureRepository.Check(row, input.Version);
        if (row.IsShared) throw new BusinessException("共享清单须保留共同记录");
        var tasks = await Store.Own<TodoTask>().Where(x => x.ListId == id).ToListAsync();
        if (input.TargetListId == id || input.MoveToUnlisted && input.TargetListId != null || !input.MoveToUnlisted && input.TargetListId == null && tasks.Count > 0) throw new BusinessException("请选择任务移入的清单或未分类");
        if (input.TargetListId is long target && (await Store.Get<TodoList>(target)).IsShared)
            throw new BusinessException("不能将已有待办移入共享清单");
        foreach (var task in tasks) { task.ListId = input.TargetListId; await Store.Save(task); await repository.Record(task, "move"); await repository.Schedule(task); }
        row.IsDeleted = true; await Store.Save(row); return id;
    }));
    /// <summary>待办：将提醒标记为已读。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public Task<long> ReadReminder(long id) => Write(async () =>
    {
        var row = await Store.Get<TodoReminder>(id); if (row.State != "delivered") throw new BusinessException("提醒不可用");
        if (row.ReadAt == null) { row.ReadAt = DateTime.UtcNow; await Store.Save(row); } return id;
    });
}
