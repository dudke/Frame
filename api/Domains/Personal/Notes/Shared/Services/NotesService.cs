// 页面路由 /personal/notes/entries
// 页面路由 /personal/notes/history
// 页面路由 /personal/notes/notebooks
using API.Authentication.Services;
using API.Common.Repositories;
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Entities;
using API.Domains.Personal.Repositories;
using API.Infrastructure;
using API.Tools.Common;
using System.Text.Json;
using System.Globalization;
using MiniExcelLibs;
using MiniExcelLibs.OpenXml;
using System.Security.Cryptography;

namespace API.Domains.Personal.Services;

/// <summary>
/// 私人便签与附件业务 附件和正文在同一次提交中保存
/// </summary>
/// <param name="repository">本人边界仓储</param>
/// <param name="unit">事务与跨实例便签锁</param>
/// <param name="current">当前身份</param>
/// <param name="storage">组织私有存储</param>
/// <param name="limits">文件大小限制</param>
/// <param name="logger">失败附件清理诊断</param>
/// <param name="reader">已授权的读取对象</param>
public sealed class NotesService(NotesRepository repository, DatabaseUnitOfWork unit, CurrentUser current, PersonalFileRepository storage,
    FrameworkOptions limits, ILogger<NotesService> logger, PersonalReadService reader)
{
    /// <summary>
    /// 生成与数据库微秒精度一致的 UTC 时间
    /// </summary>
    /// <returns>截断到微秒的当前时间</returns>
    private static DateTime Now() => new(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);
    /// <summary>
    /// 投影附件公开元数据 不返回服务器存储路径
    /// </summary>
    /// <param name="file">本人便签附件</param>
    /// <returns>附件公开信息</returns>
    private static object FileView(NoteAttachment file) => new { file.Id, file.NoteId, file.FileName, file.Length };
    /// <summary>
    /// 将数据库竖线分隔的标签还原为编码数组
    /// </summary>
    /// <param name="value">数据库标签字段</param>
    /// <returns>非空标签编码</returns>
    private static string[] Tags(string value) => value.Split('|', StringSplitOptions.RemoveEmptyEntries);
    /// <summary>
    /// 组装便签响应并使用修改时间作为并发版本
    /// </summary>
    /// <param name="note">已校验归属的便签</param>
    /// <param name="files">便签附件元数据</param>
    /// <returns>便签公开内容及版本</returns>
    private static object View(PersonalNote note, IEnumerable<NoteAttachment> files) => new
    {
        note.Id, notebookId = note.NotebookId ?? 0, note.Title, note.Content, tags = Tags(note.Tags), note.IsPinned, note.CreatedAt,
        note.UpdatedAt, version = note.UpdatedAt, attachments = files.Select(FileView).ToArray()
    };

    /// <summary>
    /// 查询本人便签摘要及当前页附件元数据
    /// </summary>
    /// <param name="query">经过参数校验的筛选</param>
    /// <returns>分页结果</returns>
    public async Task<object> ListAsync(NoteQuery query)
    {
        ValidateQuery(query);
        var (items, total) = await repository.ListAsync(query);
        var files = items.Count == 0 ? [] : await repository.FilesAsync(items.Select(x => x.Id).ToArray());
        var grouped = files.ToLookup(x => x.NoteId);
        return new { items = items.Select(x => View(x, grouped[x.Id])), total, query.Page, query.PageSize };
    }

    /// <summary>
    /// 统一校验列表和导出的日期范围及分页参数
    /// </summary>
    /// <param name="query">查询条件</param>
    /// <returns>校验完成</returns>
    private void ValidateQuery(NoteQuery query)
    {
        if (query.Keywords == null || query.Keywords.Length > limits.MaxFilterValues
            || query.Keywords.Any(x => x == null || x.Length > Math.Min(200, limits.MaxFilterLength))
            || query.KeywordOperator is not ("contains" or "eq" or "notContains" or "in"))
            throw new BusinessException("查询值数量或长度超限");
        if ((long)query.Page * query.PageSize > int.MaxValue || query.From.HasValue && query.From.Value.Kind != DateTimeKind.Utc
            || query.Until.HasValue && query.Until.Value.Kind != DateTimeKind.Utc || query.From >= query.Until)
            throw new BusinessException("分页或日期范围无效");
    }

    /// <summary>
    /// 读取完整便签 正文不受摘要长度限制
    /// </summary>
    /// <param name="id">便签标识</param>
    /// <returns>完整便签及附件</returns>
    public async Task<object> DetailAsync(long id)
    {
        var note = await RequiredAsync(id);
        return View(note, await repository.FilesAsync([id]));
    }

    /// <summary>
    /// 读取本人使用过的标签及上传大小约束
    /// </summary>
    /// <param name="notebookId">当前便签本 空值表示全部</param>
    /// <returns>标签及容量设置</returns>
    public async Task<object> OptionsAsync(long? notebookId = null)
    {
        var tags = (await repository.TagsAsync()).SelectMany(Tags).Distinct().Order().ToArray();
        if (notebookId != null) await ValidateNotebookAsync(notebookId.Value);
        return new { tags, tagNames = await repository.TagNamesAsync(tags), limits.MaxUploadBytes, notebookName = await NotebookNameAsync(notebookId == 0 ? null : notebookId) };
    }

    /// <summary>
    /// 保存正文和附件 任一数据库步骤失败时回滚并清理本次新文件
    /// </summary>
    /// <param name="id">编辑时的便签标识 新建为空</param>
    /// <param name="input">便签正文与本次附件</param>
    /// <param name="token">请求取消令牌</param>
    /// <returns>保存后的完整记录</returns>
    public async Task<object> SaveAsync(long? id, NoteInput input, CancellationToken token)
    {
        string content;
        try { content = JsonSerializer.Deserialize<string>(input.ContentJson) ?? ""; }
        catch (JsonException) { throw new BusinessException("便签正文格式无效"); }
        var tags = (input.Tags ?? "").Split([',', '，'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
        if (tags.Length > 20 || string.Join("|", tags).Length + 2 > 1000 || tags.Any(x => x.Length > 100 || x.Contains('|'))) throw new BusinessException("便签标签最多二十个，每个不超过一百字，总长度不超过一千字且不能包含竖线");
        if (input.Files.Any(file => file.Length <= 0 || file.Length > limits.MaxUploadBytes))
            throw new BusinessException("文件为空或超过上传限制", HttpStatusCode.RequestEntityTooLarge);
        var newFiles = new List<NoteAttachment>();
        try
        {
            await unit.ExecuteAsync(async () =>
            {
                var note = id.HasValue ? await RequiredAsync(id.Value) : new PersonalNote
                    { OrganizationId = null, CreatedByUserId = current.Id, CreatedAt = Now() };
                // 旧标签允许原值保留 新增值必须来自启用字典 避免维护字典权限成为业务前置条件
                var addedTags = tags.Except(Tags(note.Tags), StringComparer.Ordinal).ToArray();
                if (!await repository.ValidTagsAsync(addedTags)) throw new BusinessException("请选择有效的便签标签");
                var existing = id.HasValue ? await repository.FilesAsync([note.Id]) : [];
                var retained = input.RetainedAttachmentIds.Distinct().ToArray();
                if (retained.Any(value => existing.All(x => x.Id != value))) throw new BusinessException("附件不属于当前便签", HttpStatusCode.NotFound);
                if (id.HasValue && (input.Version is null || UtcTime.FromDatabase(input.Version.Value) != note.UpdatedAt))
                    throw new BusinessException("便签已被修改，请重新加载后再保存", HttpStatusCode.Conflict);
                if (string.IsNullOrWhiteSpace(content) && string.IsNullOrWhiteSpace(input.Title) && input.Files.Count == 0 && retained.Length == 0)
                    throw new BusinessException("请填写便签内容或添加附件");
                var previousVersion = note.UpdatedAt;
                await ValidateNotebookAsync(input.NotebookId);
                var moving = id.HasValue && (note.NotebookId ?? 0) != input.NotebookId;
                if (moving && !await current.CanAsync("notes:move")) throw new BusinessException("没有该操作的权限", HttpStatusCode.Forbidden);
                if (moving) await EnsurePrivateMoveAsync(note.NotebookId, input.NotebookId);
                var previousNotebookName = moving ? await NotebookNameAsync(note.NotebookId) : "";
                if (id.HasValue) await EnsureBaselineAsync(note);
                note.NotebookId = input.NotebookId == 0 ? null : input.NotebookId;
                note.Title = (input.Title ?? "").Trim();
                note.Content = content;
                note.Tags = tags.Length == 0 ? "" : "|" + string.Join("|", tags) + "|";
                note.IsPinned = input.IsPinned;
                note.UpdatedAt = Now();
                note.UpdateByUserId = current.Id;
                if (previousVersion.HasValue && note.UpdatedAt <= previousVersion) note.UpdatedAt = previousVersion.Value.AddTicks(10);
                if (id.HasValue)
                {
                    if (await repository.UpdateAsync(note, previousVersion!.Value) == 0)
                        throw new BusinessException("便签已被修改，请重新加载后再保存", HttpStatusCode.Conflict);
                }
                else await repository.InsertAsync(note);
                foreach (var file in input.Files)
                {
                    var fileName = Path.GetFileName(file.FileName.Replace('\\', '/'));
                    if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 260) throw new BusinessException("文件名无效");
                    await using var stream = file.OpenReadStream();
                    var stored = await storage.SaveAsync(stream, fileName, token);
                    newFiles.Add(new NoteAttachment { NoteId = note.Id, OrganizationId = null,
                        CreatedByUserId = current.Id, FileName = fileName, StorageKey = stored.Key, Length = stored.Length });
                    if (stored.Length == 0) throw new BusinessException("文件不能为空");
                }
                if (newFiles.Count > 0) await repository.InsertFilesAsync(newFiles);
                var resolved = System.Text.RegularExpressions.Regex.Replace(content, @"!\[([^\]]*)\]\(attachment-upload://(\d+)\)", match =>
                {
                    if (!int.TryParse(match.Groups[2].Value, out var index) || index < 0 || index >= newFiles.Count)
                        throw new BusinessException("正文图片引用无效");
                    return $"![{match.Groups[1].Value}](attachment://{newFiles[index].Id})";
                });
                foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(resolved, @"!\[[^\]]*\]\(attachment://(\d+)\)"))
                    if (!long.TryParse(match.Groups[1].Value, out var attachmentId) || !retained.Contains(attachmentId) && newFiles.All(file => file.Id != attachmentId))
                        throw new BusinessException("正文图片不属于当前便签");
                if (resolved != note.Content)
                {
                    note.Content = resolved;
                    if (await repository.UpdateAsync(note, note.UpdatedAt!.Value) == 0)
                        throw new BusinessException("便签已被修改，请重新加载后再保存", HttpStatusCode.Conflict);
                }
                var removed = existing.Where(x => !retained.Contains(x.Id)).Select(x => x.Id).ToArray();
                if (removed.Length > 0) await repository.RemoveFilesAsync(removed);
                await RecordHistoryAsync(note, id.HasValue ? moving ? "move" : "update" : "create", previousNotebookName);
                id = note.Id;
                return true;
            }, NotesRepository.WriteLock, catalog: true);
        }
        catch
        {
            foreach (var file in newFiles)
            {
                try { await storage.DeleteAsync(file.StorageKey, CancellationToken.None); }
                catch (Exception error) { logger.LogError(error, "便签失败上传文件清理失败 {AttachmentId}", file.Id); }
            }
            throw;
        }
        return await DetailAsync(id!.Value);
    }

    public Task<object> PinAsync(long id, bool isPinned, DateTime version) => unit.ExecuteAsync<object>(async () =>
    {
        var note = await RequiredAsync(id);
        var previous = UtcTime.FromDatabase(version);
        if (note.UpdatedAt != previous)
            throw new BusinessException("便签已被修改，请重新加载后再置顶", HttpStatusCode.Conflict);

        if (note.IsPinned != isPinned)
        {
            await EnsureBaselineAsync(note);
            note.IsPinned = isPinned;
            var now = Now();
            note.UpdatedAt = now > previous ? now : previous.AddTicks(10);
            note.UpdateByUserId = current.Id;
            if (await repository.UpdateAsync(note, previous) == 0)
                throw new BusinessException("便签已被修改，请重新加载后再置顶", HttpStatusCode.Conflict);
            await RecordHistoryAsync(note, "update");
        }

        return new { note.IsPinned, version = note.UpdatedAt };
    }, NotesRepository.WriteLock, catalog: true);

    /// <summary>
    /// 按版本软删除本人便签及附件 元数据和文件保留用于审计
    /// </summary>
    /// <param name="id">便签标识</param>
    /// <param name="version">客户端读取的最后修改时间</param>
    /// <returns>删除任务</returns>
    public async Task DeleteAsync(long id, DateTime version)
    {
        await unit.ExecuteAsync(async () =>
        {
            var note = await RequiredAsync(id);
            await EnsureBaselineAsync(note);
            note.IsDeleted = true;
            note.UpdatedAt = Now();
            note.UpdateByUserId = current.Id;
            if (await repository.UpdateAsync(note, UtcTime.FromDatabase(version)) == 0)
                throw new BusinessException("便签已被修改，请重新加载后再保存", HttpStatusCode.Conflict);
            var files = await repository.FilesAsync([id]);
            await RecordHistoryAsync(note, "delete");
            if (files.Count > 0) await repository.RemoveFilesAsync(files.Select(x => x.Id).ToArray());
            return true;
        }, NotesRepository.WriteLock, catalog: true);
    }

    /// <summary>
    /// 验证附件和关联便签的组织及本人归属后打开文件
    /// </summary>
    /// <param name="id">附件标识</param>
    /// <param name="token">取消令牌</param>
    /// <returns>文件流及原始名称</returns>
    public async Task<(Stream Stream, string Name)> DownloadAsync(long id, CancellationToken token)
    {
        var file = await repository.FileAsync(id);
        if (file == null || await repository.FindAsync(file.NoteId) == null)
            throw new BusinessException("附件不存在", HttpStatusCode.NotFound);
        return (await storage.OpenReadAsync(file.StorageKey, token), file.FileName);
    }

    /// <summary>
    /// 获取本人可访问的便签 不向其他用户泄露记录存在性
    /// </summary>
    /// <param name="id">便签标识</param>
    /// <returns>便签</returns>
    private async Task<PersonalNote> RequiredAsync(long id) => await repository.FindAsync(id)
        ?? throw new BusinessException("便签不存在", HttpStatusCode.NotFound);


    /// <summary>
    /// 业务快照与去重指纹使用的稳定序列化规则
    /// </summary>
    private static readonly JsonSerializerOptions ContentJson = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// 验证便签本属于当前组织和本人
    /// </summary>
    /// <param name="id">便签本标识 零为默认本</param>
    /// <returns>校验完成</returns>
    private async Task EnsurePrivateMoveAsync(long? source, long target)
    {
        if (source is long sourceId && (await repository.FindNotebookAsync(sourceId))?.IsShared == true
            || target != 0 && (await repository.FindNotebookAsync(target))?.IsShared == true)
            throw new BusinessException("不能在个人便签本与共享便签本之间移动便签");
    }

    private async Task ValidateNotebookAsync(long id)
    {
        if (id < 0 || id != 0 && await repository.FindNotebookAsync(id) == null)
            throw new BusinessException("便签本不存在", HttpStatusCode.NotFound);
    }

    /// <summary>
    /// 读取本人便签本及数量
    /// </summary>
    /// <returns>便签本和统计</returns>
    public Task<object> NotebooksAsync() => repository.NotebooksAsync();

    /// <summary>
    /// 保留历史时记录当时的便签本名称 默认本使用空值避免固定语言
    /// </summary>
    /// <param name="id">便签本标识</param>
    /// <returns>当时的业务名称</returns>
    private async Task<string> NotebookNameAsync(long? id) => id == null ? "" : (await repository.FindNotebookAsync(id.Value))?.Name ?? "";

    /// <summary>
    /// 首次变更前保存原有版本 不伪造此前未记录的操作
    /// </summary>
    /// <param name="note">尚未修改的完整便签</param>
    /// <returns>原版本保留任务</returns>
    private async Task EnsureBaselineAsync(PersonalNote note)
    {
        if (!await repository.HasHistoryAsync(note.Id)) await RecordHistoryAsync(note, "baseline");
    }

    /// <summary>
    /// 在当前事务内保存完整正文及附件公开元数据快照
    /// </summary>
    /// <param name="note">当前完整内容</param>
    /// <param name="operation">固定操作类型</param>
    /// <param name="previousNotebookName">移动前的便签本名称</param>
    /// <returns>写入任务</returns>
    private async Task RecordHistoryAsync(PersonalNote note, string operation, string previousNotebookName = "")
    {
        var files = await repository.FilesAsync([note.Id]);
        await repository.InsertHistoryAsync(new PersonalNoteHistory
        {
            OrganizationId = null, CreatedByUserId = current.Id, CreatedAt = Now(),
            NoteId = note.Id, NotebookId = note.NotebookId, NotebookName = note.NotebookId == null ? "默认便签本" : await NotebookNameAsync(note.NotebookId),
            PreviousNotebookName = previousNotebookName, Title = note.Title, Content = note.Content,
            Tags = note.Tags, IsPinned = note.IsPinned, Operation = operation, VersionAt = note.UpdatedAt ?? note.CreatedAt,
            AttachmentsJson = JsonSerializer.Serialize(files.Select(x => new { id = x.Id.ToString(), x.FileName, x.Length }), ContentJson)
        });
    }

    /// <summary>
    /// 分页查询本人历史摘要 日期和偏移量与便签查询采用相同边界
    /// </summary>
    /// <param name="input">历史筛选条件</param>
    /// <returns>分页历史</returns>
    public async Task<object> HistoryAsync(NoteHistoryQuery input)
    {
        ValidateQuery(new NoteQuery { Page = input.Page, PageSize = input.PageSize, From = input.From, Until = input.Until });
        if (input.PageSize > limits.MaxPageSize) throw new BusinessException("每页不能超过 {0} 条", HttpStatusCode.BadRequest, limits.MaxPageSize);
        var predicate = FieldCatalog.Predicate<PersonalNoteHistory>(input.Filters, limits, definitions:
        [
            new("Title", "便签标题", "text", true, false), new("NotebookName", "便签本名称", "text", true, false),
            new("Operation", "操作类型", "text", true, false), new("CreatedAt", "记录时间", "date", true, false)
        ]);
        var (items, total) = await repository.HistoryAsync(input, predicate);
        return new { items = items.Select(x => new { x.Id, x.NoteId, notebookId = x.NotebookId ?? 0, x.NotebookName,
            x.PreviousNotebookName, x.Title, x.Operation, x.CreatedAt, x.VersionAt }), total, input.Page, input.PageSize };
    }

    /// <summary>
    /// 查看本人历史正文 不开放快照的修改或恢复操作
    /// </summary>
    /// <param name="id">历史标识</param>
    /// <returns>完整只读快照</returns>
    public async Task<object> HistoryDetailAsync(long id, bool includeChanges = false)
    {
        var item = await repository.HistoryDetailAsync(id) ?? throw new BusinessException("历史记录不存在", HttpStatusCode.NotFound);
        var changes = includeChanges ? await HistoryChangesAsync(item) : null;
        return new { item.Id, item.NoteId, notebookId = item.NotebookId ?? 0, item.NotebookName, item.PreviousNotebookName, changes,
            item.Title, content = changes == null ? item.Content : null, tags = Tags(item.Tags), item.IsPinned, item.Operation, item.CreatedAt, item.VersionAt,
            attachments = JsonSerializer.Deserialize<JsonElement>(item.AttachmentsJson) };
    }

    private async Task<object?> HistoryChangesAsync(PersonalNoteHistory item)
    {
        if (item.Operation is "create" or "import" or "baseline") return null;
        var previous = await repository.PreviousHistoryAsync(item);
        if (previous == null) return null;

        var changes = new List<object>();
        void Add(string field, string before, string after, bool force = false)
        {
            if (force || !string.Equals(before, after, StringComparison.Ordinal)) changes.Add(new { field, before, after });
        }

        string DisplayContent(string value) => System.Text.RegularExpressions.Regex.Replace(value,
            @"!\[[^\]]*\]\(attachment://\d+\)", "[图片]");
        string AttachmentNames(JsonElement rows) =>
            string.Join("\n", rows.EnumerateArray().Select(x => x.GetProperty("fileName").GetString()));

        var oldTags = Tags(previous.Tags);
        var newTags = Tags(item.Tags);
        var names = await repository.TagNamesAsync(oldTags.Union(newTags).ToArray());
        string TagText(string[] codes) => string.Join("、", codes.Select(code => names.GetValueOrDefault(code, code)));

        if (item.Operation == "delete") Add("状态", "正常", "已删除");
        Add("标题", previous.Title, item.Title);
        Add("正文", DisplayContent(previous.Content), DisplayContent(item.Content), previous.Content != item.Content);
        if (previous.NotebookId != item.NotebookId) Add("便签本", previous.NotebookName, item.NotebookName, true);
        if (!oldTags.ToHashSet().SetEquals(newTags)) Add("标签", TagText(oldTags), TagText(newTags), true);
        Add("置顶", previous.IsPinned ? "已置顶" : "未置顶", item.IsPinned ? "已置顶" : "未置顶");
        var oldFiles = JsonSerializer.Deserialize<JsonElement>(previous.AttachmentsJson);
        var newFiles = JsonSerializer.Deserialize<JsonElement>(item.AttachmentsJson);
        var compareIds = oldFiles.EnumerateArray().All(x => x.TryGetProperty("id", out _))
            && newFiles.EnumerateArray().All(x => x.TryGetProperty("id", out _));
        IEnumerable<string> AttachmentKeys(JsonElement rows) => rows.EnumerateArray()
            .Select(x => compareIds ? x.GetProperty("id").GetString() ?? "" : x.GetProperty("fileName").GetRawText() + ":" + x.GetProperty("length").GetRawText())
            .Order(StringComparer.Ordinal);
        if (!AttachmentKeys(oldFiles).SequenceEqual(AttachmentKeys(newFiles)))
            Add("附件", AttachmentNames(oldFiles), AttachmentNames(newFiles), true);
        return changes;
    }

    /// <summary>
    /// 在便签共用事务锁内创建或重命名便签本
    /// </summary>
    /// <param name="id">已有便签本标识</param>
    /// <param name="input">名称及版本</param>
    /// <returns>保存完成</returns>
    public Task<bool> SaveNotebookAsync(long? id, NotebookInput input) => unit.ExecuteAsync(async () =>
    {
        var name = input.Name.Trim();
        if (name.Length == 0) throw new BusinessException("请填写便签本名称");
        var converting = id == 0;
        if (converting)
        {
            await current.RequireAsync("notebooks:create");
            await current.RequireAsync("notes:move");
            if (await repository.HasPrivateNotebookAsync(name))
                throw new BusinessException("已有同名便签本，请使用其他名称");
            if (!await repository.HasUnassignedNotesAsync() && await repository.HasPrivateNotebookAsync())
                throw new BusinessException("没有需要转换的未归类便签");
        }
        var book = id == null || converting ? new PersonalNotebook { OrganizationId = null, CreatedByUserId = current.Id, CreatedAt = Now() }
            : await repository.FindNotebookAsync(id.Value) ?? throw new BusinessException("便签本不存在", HttpStatusCode.NotFound);
        if (book.CreatedByUserId != current.Id) throw new BusinessException("只有创建者可以管理便签本", HttpStatusCode.Forbidden);
        var version = book.UpdatedAt;
        if (id != null && !converting && (input.Version == null || UtcTime.FromDatabase(input.Version.Value) != version))
            throw new BusinessException("便签本已变化，请刷新后重试", HttpStatusCode.Conflict);
        book.Name = name;
        if (input.Icon != null) book.Icon = input.Icon;
        book.UpdatedAt = Now();
        if (version != null && book.UpdatedAt <= version) book.UpdatedAt = version.Value.AddTicks(10);
        book.UpdateByUserId = current.Id;
        if (await repository.SaveNotebookAsync(book, version) == 0) throw new BusinessException("便签本已变化，请刷新后重试", HttpStatusCode.Conflict);
        if (converting) await repository.FileUnassignedNotesAsync(book.Id, book.UpdatedAt!.Value);
        return true;
    }, NotesRepository.WriteLock, catalog: true);

    /// <summary>
    /// 仅允许软删除空便签本 默认本不参与删除
    /// </summary>
    /// <param name="id">本人便签本标识</param>
    /// <param name="version">原版本</param>
    /// <returns>删除完成</returns>
    public Task<bool> DeleteNotebookAsync(long id, DateTime version) => unit.ExecuteAsync(async () =>
    {
        var book = await repository.FindNotebookAsync(id) ?? throw new BusinessException("便签本不存在", HttpStatusCode.NotFound);
        if (book.CreatedByUserId != current.Id || book.IsShared) throw new BusinessException("共享便签本须保留共同记录");
        if (await repository.NotebookHasNotesAsync(id)) throw new BusinessException("请先移动本内便签再删除便签本");
        book.IsDeleted = true;
        book.UpdatedAt = Now();
        book.UpdateByUserId = current.Id;
        if (await repository.SaveNotebookAsync(book, UtcTime.FromDatabase(version)) == 0)
            throw new BusinessException("便签本已变化，请刷新后重试", HttpStatusCode.Conflict);
        return true;
    }, NotesRepository.WriteLock, catalog: true);

    /// <summary>
    /// 只移动便签归属 不改变正文及附件
    /// </summary>
    /// <param name="id">本人便签标识</param>
    /// <param name="input">目标及版本</param>
    /// <returns>移动完成</returns>
    public Task<bool> MoveAsync(long id, NoteMoveInput input) => unit.ExecuteAsync(async () =>
    {
        await ValidateNotebookAsync(input.NotebookId);
        var note = await RequiredAsync(id);
        if (note.UpdatedAt != UtcTime.FromDatabase(input.Version)) throw new BusinessException("便签已被修改，请重新加载后再保存", HttpStatusCode.Conflict);
        if ((note.NotebookId ?? 0) == input.NotebookId) return true;
        await EnsurePrivateMoveAsync(note.NotebookId, input.NotebookId);
        await EnsureBaselineAsync(note);
        var previousNotebookName = await NotebookNameAsync(note.NotebookId);
        note.NotebookId = input.NotebookId == 0 ? null : input.NotebookId;
        note.UpdatedAt = Now();
        if (note.UpdatedAt <= UtcTime.FromDatabase(input.Version)) note.UpdatedAt = UtcTime.FromDatabase(input.Version).AddTicks(10);
        note.UpdateByUserId = current.Id;
        if (await repository.UpdateAsync(note, UtcTime.FromDatabase(input.Version)) == 0)
            throw new BusinessException("便签已被修改，请重新加载后再保存", HttpStatusCode.Conflict);
        await RecordHistoryAsync(note, "move", previousNotebookName);
        return true;
    }, NotesRepository.WriteLock, catalog: true);
    /// <summary>
    /// 按当前查询导出本人全部匹配便签 包含完整附件 超限整体失败
    /// </summary>
    /// <param name="query">与列表相同的筛选和排序 不限制分页</param>
    /// <param name="token">取消令牌</param>
    /// <param name="template">是否只生成空模板</param>
    /// <returns>包含正文及附件附表的工作簿</returns>
    public Task<byte[]> ExportAsync(NoteQuery query, CancellationToken token, bool template = false) => unit.ExecuteAsync(async () =>
    {
        ValidateQuery(query);
        // 主表保持可编辑的业务列 超长正文与附件内容放在附表
        using var notes = WorkbookFiles.Table<NoteWorkbookRow>(typeof(PersonalNote), "Index", "Title", "Content", "Tags", "IsPinned", "AttachmentNames");
        using var bodies = WorkbookFiles.Table<NoteWorkbookRow>(typeof(PersonalNote), "NoteIndex", "Part", "Content");
        using var files = WorkbookFiles.Table<NoteWorkbookRow>(typeof(PersonalNote), "NoteIndex", "FileIndex", "FileName", "Part", "PartCount", "Data");
        var index = 0;
        long total = 0;
        if (!template)
            foreach (var note in await repository.AllAsync(limits.MaxExportRows, query))
            {
                token.ThrowIfCancellationRequested();
                var item = await ReadTransferItemAsync(note, token);
                var chunks = WorkbookFiles.TextChunks(item.Content).ToArray();
                notes.Rows.Add(++index, item.Title, chunks.FirstOrDefault() ?? "", string.Join(", ", item.Tags), ApiMessages.Text(item.IsPinned ? "是" : "否"), WorkbookFiles.TextChunks(string.Join("、", item.Attachments.Select(x => x.FileName))).FirstOrDefault() ?? "");
                for (var part = 1; part < chunks.Length; part++) bodies.Rows.Add(index, part + 1, chunks[part]);
                var fileIndex = 0;
                foreach (var file in item.Attachments)
                {
                    fileIndex++;
                    var parts = WorkbookFiles.TextChunks(Convert.ToBase64String(file.Data)).ToArray();
                    for (var part = 0; part < parts.Length; part++) files.Rows.Add(index, fileIndex, file.FileName, part + 1, parts.Length, parts[part]);
                    total += file.Data.LongLength;
                }
                total += item.Content.Length * 2L;
                if (total > limits.MaxExpandedBytes) throw new BusinessException("工作簿内容过大");
            }
        using var output = new MemoryStream();
        await MiniExcel.SaveAsAsync(output, new Dictionary<string, object> { [ApiMessages.Text("便签")] = notes, [ApiMessages.Text("正文续页")] = bodies, [ApiMessages.Text("附件")] = files },
            configuration: new OpenXmlConfiguration { EnableWriteFilePath = false, FreezeRowCount = 1 });
        if (output.Length > limits.MaxUploadBytes) throw new BusinessException("便签备份超过文件大小限制");
        return output.ToArray();
    }, NotesRepository.WriteLock, catalog: true);

    /// <summary>
    /// 导入便签工作簿 在本人目标便签本内去重 整批失败清理附件
    /// </summary>
    /// <param name="file">按便签模板填写或此前导出的工作簿</param>
    /// <param name="token">取消令牌</param>
    /// <param name="notebookId">导入目标便签本 零为默认本</param>
    /// <returns>新增与跳过数量</returns>
    public async Task<object> ImportAsync(IFormFile file, CancellationToken token, long notebookId = 0)
    {
        var imported = await ReadWorkbookAsync(file);
        // 所有记录在写入前完成校验 避免边校验边写入
        foreach (var item in imported)
        {
            if (item is null || item.Title is null || item.Title.Length > 200 || item.Content is null || item.Tags is null
                || item.Tags.Length > 20 || string.Join("|", item.Tags).Length + 2 > 1000 || item.Tags.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 100 || x.IndexOfAny(['|', ',', '，']) >= 0)
                || item.Attachments is null || item.Attachments.Any(x => x is null || string.IsNullOrWhiteSpace(x.FileName)
                    || x.FileName.Length > 260 || x.FileName.IndexOfAny(['/', '\\']) >= 0 || x.Data is null || x.Data.Length == 0 || x.Data.Length > limits.MaxUploadBytes)
                || string.IsNullOrWhiteSpace(item.Title) && string.IsNullOrWhiteSpace(item.Content) && item.Attachments.Count == 0)
                throw new BusinessException("便签备份内容无效");
        }
        var written = new List<NoteAttachment>();
        try
        {
            return await unit.ExecuteAsync<object>(async () =>
            {
                await ValidateNotebookAsync(notebookId);
                if (notebookId != 0 && (await repository.FindNotebookAsync(notebookId))?.IsShared == true)
                    throw new BusinessException("共享便签本暂不支持工作簿导入");
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var note in await repository.AllAsync(limits.MaxExportRows, new NoteQuery { NotebookId = notebookId }))
                    seen.Add(Fingerprint(await ReadTransferItemAsync(note, token)));
                var inserted = 0;
                foreach (var item in imported)
                {
                    token.ThrowIfCancellationRequested();
                    if (!seen.Add(Fingerprint(item))) continue;
                    var note = new PersonalNote { NotebookId = notebookId == 0 ? null : notebookId, OrganizationId = null, CreatedByUserId = current.Id,
                        UpdateByUserId = current.Id, CreatedAt = Now(), UpdatedAt = Now(), Title = item.Title.Trim(), Content = item.Content,
                        Tags = item.Tags.Length == 0 ? "" : "|" + string.Join("|", item.Tags.Distinct()) + "|", IsPinned = item.IsPinned };
                    await repository.InsertAsync(note);
                    foreach (var attachment in item.Attachments)
                    {
                        using var stream = new MemoryStream(attachment.Data, false);
                        var stored = await storage.SaveAsync(stream, attachment.FileName, token);
                        var target = new NoteAttachment { NoteId = note.Id, OrganizationId = null,
                            CreatedByUserId = current.Id, FileName = attachment.FileName, StorageKey = stored.Key, Length = stored.Length };
                        written.Add(target);
                        await repository.InsertFilesAsync([target]);
                    }
                    await RecordHistoryAsync(note, "import");
                    inserted++;
                }
                return new { inserted, skipped = imported.Count - inserted };
            }, NotesRepository.WriteLock, catalog: true);
        }
        catch
        {
            foreach (var attachment in written)
            {
                try { await storage.DeleteAsync(attachment.StorageKey, CancellationToken.None); }
                catch (Exception error) { logger.LogError(error, "便签导入失败附件清理失败 {AttachmentId}", attachment.Id); }
            }
            throw;
        }
    }

    /// <summary>
    /// 读取便签工作簿及附表 所有内容仍按当前本人边界导入
    /// </summary>
    /// <param name="file">便签模板填写的工作簿</param>
    /// <returns>待校验和去重的业务内容</returns>
    private async Task<List<NoteTransferItem>> ReadWorkbookAsync(IFormFile file)
    {
        using var stream = await WorkbookFiles.ReadAsync(file, limits);
        try
        {
            var first = WorkbookFiles.Validate(stream, limits);
            stream.Position = 0;
            var sheets = MiniExcel.GetSheetNames(stream);
            var normalize = WorkbookFiles.Mapper<NoteWorkbookRow>(typeof(PersonalNote));
            List<IDictionary<string, object>> Read(string name)
            {
                name = WorkbookFiles.Sheet(sheets, name) ?? "";
                if (name.Length == 0) return [];
                stream.Position = 0;
                WorkbookFiles.Validate(stream, limits, name);
                WorkbookFiles.ValidateHeaders(stream, name, normalize);
                return MiniExcel.Query(stream, useHeaderRow: true, sheetName: name, excelType: ExcelType.XLSX)
                    .Cast<IDictionary<string, object>>().Select(normalize).Where(row => row.Values.Any(value => !string.IsNullOrWhiteSpace(Convert.ToString(value, CultureInfo.InvariantCulture)))).ToList();
            }
            string Text(IDictionary<string, object> row, string key) => Convert.ToString((row.TryGetValue(key, out var cell) ? cell : null), CultureInfo.InvariantCulture) ?? "";
            int Number(IDictionary<string, object> row, string key) => int.TryParse(Text(row, key), out var value) && value > 0 ? value : throw new BusinessException("便签工作簿格式无效");
            var rows = Read(first);
            if (rows.Count > limits.MaxImportRows) throw new BusinessException("单次最多导入 {0} 行", HttpStatusCode.BadRequest, limits.MaxImportRows);
            var items = new Dictionary<int, NoteTransferItem>();
            foreach (var row in rows)
            {
                if (!row.ContainsKey("Title") || !row.ContainsKey("Content")) throw new BusinessException("便签工作簿格式无效");
                var id = string.IsNullOrWhiteSpace(Text(row, "Index")) ? items.Count + 1 : Number(row, "Index");
                var pinned = Text(row, "IsPinned");
                if (!items.TryAdd(id, new(Text(row, "Title"), Text(row, "Content"), Text(row, "Tags").Split([',', '，'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), pinned.Length > 0 && WorkbookFiles.Boolean(pinned), [])))
                    throw new BusinessException("便签工作簿格式无效");
            }
            foreach (var group in Read("正文续页").GroupBy(row => Number(row, "NoteIndex")))
            {
                if (!items.TryGetValue(group.Key, out var item)) throw new BusinessException("便签工作簿格式无效");
                var ordered = group.OrderBy(row => Number(row, "Part")).ToArray();
                if (!ordered.Select(row => Number(row, "Part")).SequenceEqual(Enumerable.Range(2, ordered.Length))) throw new BusinessException("便签工作簿格式无效");
                items[group.Key] = item with { Content = item.Content + string.Concat(ordered.Select(row => Text(row, "Content"))) };
            }
            foreach (var group in Read("附件").GroupBy(row => (Note: Number(row, "NoteIndex"), File: Number(row, "FileIndex"))))
            {
                if (!items.TryGetValue(group.Key.Note, out var item)) throw new BusinessException("便签工作簿格式无效");
                var ordered = group.OrderBy(row => Number(row, "Part")).ToArray();
                var name = Text(ordered[0], "FileName");
                if (!ordered.Select(row => Number(row, "Part")).SequenceEqual(Enumerable.Range(1, ordered.Length))
                    || ordered.Any(row => Text(row, "FileName") != name || Number(row, "PartCount") != ordered.Length)) throw new BusinessException("便签工作簿格式无效");
                var encoded = string.Concat(ordered.Select(row => Text(row, "Data")));
                if (encoded.Length > (limits.MaxUploadBytes + 2L) / 3 * 4) throw new BusinessException("文件为空或超过上传限制");
                item.Attachments.Add(new(name, Convert.FromBase64String(encoded)));
            }
            return items.Values.ToList();
        }
        catch (BusinessException) { throw; }
        catch { throw new BusinessException("便签工作簿格式无效"); }
    }

    /// <summary>
    /// 读取完整备份项 附件使用实际字节并执行大小限制
    /// </summary>
    /// <param name="note">已核实本人归属的便签</param>
    /// <param name="token">取消令牌</param>
    /// <returns>业务内容及附件</returns>
    private async Task<NoteTransferItem> ReadTransferItemAsync(PersonalNote note, CancellationToken token)
    {
        var files = new List<NoteTransferFile>();
        long total = 0;
        foreach (var file in await repository.FilesAsync([note.Id]))
        {
            await using var stream = await storage.OpenReadAsync(file.StorageKey, token);
            using var bytes = new MemoryStream();
            await StorageCopy.CopyAsync(stream, bytes, limits.MaxUploadBytes, token);
            total += bytes.Length;
            if (total > limits.MaxUploadBytes) throw new BusinessException("便签备份超过文件大小限制");
            files.Add(new(file.FileName, bytes.ToArray()));
        }
        return new(note.Title, note.Content, Tags(note.Tags), note.IsPinned, files);
    }

    /// <summary>
    /// 对规范化内容及附件字节计算指纹 忽略标签和附件排列顺序
    /// </summary>
    /// <param name="item">完整业务内容</param>
    /// <returns>SHA-256 指纹</returns>
    private static string Fingerprint(NoteTransferItem item) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
    {
        title = item.Title.Trim(), item.Content, tags = item.Tags.Distinct().Order(StringComparer.Ordinal).ToArray(), item.IsPinned,
        files = item.Attachments.Select(x => new { x.FileName, hash = Convert.ToHexString(SHA256.HashData(x.Data)) })
            .OrderBy(x => x.FileName, StringComparer.Ordinal).ThenBy(x => x.hash, StringComparer.Ordinal).ToArray()
    }, ContentJson)));
}
