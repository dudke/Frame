// 页面路由 /personal/notes/entries
// 页面路由 /personal/notes/history
// 页面路由 /personal/notes/notebooks
using API.Authentication.Services;
using API.Domains.Configuration.Entities;
using API.Common.Repositories;
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Entities;
using API.Infrastructure;
using API.Domains.Personal.Services;
using API.Tools.Common;
using SqlSugar;
using System.Linq.Expressions;

namespace API.Domains.Personal.Repositories;

/// <summary>
/// 个人与共享便签仓储，按已授权账号及便签本成员关系隔离
/// </summary>
/// <param name="connections">组织数据库连接</param>
/// <param name="current">当前身份</param>
/// <param name="reader">已授权的只读查看对象</param>
public sealed class NotesRepository(DatabaseConnections connections, CurrentUser current, PersonalReadService reader)
{
    /// <summary>
    /// 按当前实体和已授权组织取得数据库连接
    /// </summary>
    // 成员变更与便签写入使用同一事务锁，撤权后不能提交已打开的编辑页。
    internal const string WriteLock = "notes:platform";
    private SqlSugarClient Db => connections.Catalog;
    /// <summary>
    /// 构造仅限已授权账号且未删除的便签查询
    /// </summary>
    /// <returns>已固定组织与本人边界的查询</returns>
    private ISugarQueryable<PersonalNote> Owned() => Db.Queryable<PersonalNote>()
        .Where(x => !x.IsDeleted && (x.NotebookId == null && x.CreatedByUserId == reader.UserId
            || SqlFunc.Subqueryable<PersonalNotebook>().Where(b => b.Id == x.NotebookId && !b.IsDeleted
                && (b.CreatedByUserId == reader.UserId && (!b.IsShared && x.CreatedByUserId == reader.UserId || b.IsShared && !reader.ViewingOthers)
                    || b.IsShared && !reader.ViewingOthers && SqlFunc.Subqueryable<NoteBookMember>()
                        .Where(m => m.NotebookId == b.Id && m.UserId == reader.UserId && !m.IsDeleted && m.Status == "active").Any())).Any()));
    /// <summary>
    /// 构造仅限已授权账号且未删除的附件查询
    /// </summary>
    /// <returns>已固定组织与本人边界的查询</returns>
    private ISugarQueryable<NoteAttachment> ActiveFiles() => Db.Queryable<NoteAttachment>()
        .Where(x => !x.IsDeleted);

    /// <summary>
    /// 按当前账号回显便签已使用的字典编码 停用值仍保留名称
    /// </summary>
    /// <param name="codes">已使用的标签编码</param>
    /// <returns>编码与显示名称</returns>
    public async Task<Dictionary<string, string>> TagNamesAsync(string[] codes)
    {
        if (codes.Length == 0) return [];
        var names = await Db.Queryable<PersonalDictionaryItem>()
            .Where(x => !x.IsDeleted && x.Scope == "account" && x.OwnerId == reader.UserId && x.Type == "note_label" && codes.Contains(x.Code))
            .Select(x => new { x.Code, x.Name }).ToListAsync();
        return names.ToDictionary(x => x.Code, x => x.Name);
    }

    /// <summary>
    /// 校验新增标签来自当前账号启用的便签分类
    /// </summary>
    /// <param name="codes">本次新增的标签编码</param>
    /// <returns>所有编码均可选</returns>
    public async Task<bool> ValidTagsAsync(string[] codes)
    {
        if (codes.Length == 0) return true;
        return await Db.Queryable<PersonalDictionaryItem>()
            .Where(x => !x.IsDeleted && x.Enabled && x.Scope == "account" && x.OwnerId == reader.UserId && x.Type == "note_label" && codes.Contains(x.Code))
            .CountAsync() == codes.Length;
    }

    /// <summary>
    /// 按本人边界读取完整备份 超出上限拒绝而非截断
    /// </summary>
    /// <param name="maximum">最大记录数</param>
    /// <param name="input">导出筛选 导入去重时为空</param>
    /// <returns>完整便签</returns>
    public async Task<List<PersonalNote>> AllAsync(int maximum, NoteQuery? input = null)
    {
        var notes = await Filtered(input ?? new NoteQuery())
            .Where(x => !SqlFunc.Subqueryable<PersonalNotebook>().Where(b => b.Id == x.NotebookId && b.IsShared).Any())
            .Take(maximum + 1).ToListAsync();
        if (notes.Count > maximum) throw new API.Tools.Common.BusinessException("便签数量超过备份处理上限");
        foreach (var note in notes) BaseRepository<PersonalNote>.NormalizeUtc(note);
        return notes;
    }

    /// <summary>
    /// 读取本人便签及数据库精度时间
    /// </summary>
    /// <param name="id">便签标识</param>
    /// <returns>记录或空值</returns>
    public async Task<PersonalNote?> FindAsync(long id) => BaseRepository<PersonalNote>.NormalizeUtc(await Owned().Where(x => x.Id == id).FirstAsync());

    /// <summary>
    /// 统一列表与导出的本人边界 筛选及排序
    /// </summary>
    /// <param name="input">分页筛选</param>
    /// <returns>未分页查询</returns>
    private ISugarQueryable<PersonalNote> Filtered(NoteQuery input)
    {
        var keyword = input.Keyword ?? "";
        var keywords = input.KeywordOperator == "in" ? input.Keywords : keyword.Length == 0 ? [] : new[] { keyword };
        var tag = "|" + input.Tag + "|";
        var query = Owned()
            .WhereIF(input.NotebookId == 0, x => x.NotebookId == null)
            .WhereIF(input.NotebookId > 0, x => x.NotebookId == input.NotebookId)
            .WhereIF(keyword.Length > 0 && input.KeywordOperator == "contains", x => x.Title.Contains(keyword) || x.Content.Contains(keyword)
            || x.Tags.Contains(keyword) || SqlFunc.Subqueryable<NoteAttachment>().Where(a => !a.IsDeleted && a.NoteId == x.Id
                && a.FileName.Contains(keyword)).Any())
            .WhereIF(keywords.Length > 0 && (input.KeywordOperator == "eq" || input.KeywordOperator == "in"), x => keywords.Contains(x.Title)
                || keywords.Contains(x.Content) || keywords.Contains(x.Tags) || SqlFunc.Subqueryable<NoteAttachment>()
                    .Where(a => !a.IsDeleted && a.NoteId == x.Id && keywords.Contains(a.FileName)).Any())
            .WhereIF(keyword.Length > 0 && input.KeywordOperator == "notContains", x => !x.Title.Contains(keyword) && !x.Content.Contains(keyword)
                && !x.Tags.Contains(keyword) && !SqlFunc.Subqueryable<NoteAttachment>().Where(a => !a.IsDeleted && a.NoteId == x.Id && a.FileName.Contains(keyword)).Any())
            .WhereIF(!string.IsNullOrEmpty(input.Tag), x => x.Tags.Contains(tag))
            .WhereIF(input.PinnedOnly, x => x.IsPinned)
            .WhereIF(input.From.HasValue, x => x.CreatedAt >= input.From!.Value)
            .WhereIF(input.Until.HasValue, x => x.CreatedAt < input.Until!.Value)
            .WhereIF(input.WithAttachments, x => SqlFunc.Subqueryable<NoteAttachment>().Where(a => !a.IsDeleted && a.NoteId == x.Id).Any());
        var predicate = FieldCatalog.Predicate<PersonalNote>(input.Filters, current.Options, definitions:
        [
            new("Title", "便签标题", "text", true, false), new("Content", "便签正文", "text", true, false),
            new("IsPinned", "是否置顶", "boolean", true, false)
        ]);
        if (predicate != null) query = query.Where(predicate);
        var order = input.OldestFirst ? OrderByType.Asc : OrderByType.Desc;
        return query.OrderBy(x => x.IsPinned, OrderByType.Desc).OrderBy(x => x.CreatedAt, order).OrderBy(x => x.Id, order);
    }

    /// <summary>
    /// 按本人边界查询分页 只返回有限正文摘要
    /// </summary>
    /// <param name="input">分页筛选</param>
    /// <returns>摘要与总数</returns>
    public async Task<(List<PersonalNote> Items, int Total)> ListAsync(NoteQuery input)
    {
        var query = Filtered(input);
        var total = await query.CountAsync();
        var items = await query
            .Select(x => new PersonalNote { Id = x.Id, NotebookId = x.NotebookId, Title = x.Title, Content = x.Content.Substring(0, 360), Tags = x.Tags,
                IsPinned = x.IsPinned, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt, OrganizationId = x.OrganizationId })
            .ToPageListAsync(input.Page, input.PageSize);
        foreach (var item in items) BaseRepository<PersonalNote>.NormalizeUtc(item);
        return (items, total);
    }

    /// <summary>
    /// 批量读取当前页附件 避免逐条便签查询
    /// </summary>
    /// <param name="ids">便签标识集合</param>
    /// <returns>私有附件记录</returns>
    public Task<List<NoteAttachment>> FilesAsync(long[] ids) => ActiveFiles().Where(x => ids.Contains(x.NoteId)).OrderBy(x => x.CreatedAt).ToListAsync();

    /// <summary>
    /// 读取本人附件 文件下载还需校验关联便签存在
    /// </summary>
    /// <param name="id">附件标识</param>
    /// <returns>附件或空值</returns>
    public Task<NoteAttachment?> FileAsync(long id) => ActiveFiles().Where(x => x.Id == id).FirstAsync()!;

    /// <summary>
    /// 读取本人标签集合 不读取正文
    /// </summary>
    /// <returns>原始标签字符串集合</returns>
    public Task<List<string>> TagsAsync() => Owned().Where(x => x.Tags != "").Select(x => x.Tags).Distinct().ToListAsync();

    /// <summary>
    /// 插入已由服务端赋予归属的便签
    /// </summary>
    /// <param name="note">便签</param>
    /// <returns>写入任务</returns>
    public Task<int> InsertAsync(PersonalNote note) => Db.Insertable(note).ExecuteCommandAsync();

    /// <summary>
    /// 在版本条件下更新本人便签 避免并发覆盖
    /// </summary>
    /// <param name="note">新业务内容</param>
    /// <param name="version">读取时的数据库版本</param>
    /// <returns>受影响行数</returns>
    public Task<int> UpdateAsync(PersonalNote note, DateTime version) => Db.Updateable(note)
        .UpdateColumns(x => new { x.NotebookId, x.Title, x.Content, x.Tags, x.IsPinned, x.IsDeleted, x.UpdatedAt, x.UpdateByUserId })
        .Where(x => x.Id == note.Id && !x.IsDeleted
            && x.UpdatedAt == version).ExecuteCommandAsync();

    /// <summary>
    /// 保存新附件元数据 只接受服务端生成的键
    /// </summary>
    /// <param name="files">附件集合</param>
    /// <returns>写入任务</returns>
    public Task<int> InsertFilesAsync(List<NoteAttachment> files) => Db.Insertable(files).ExecuteCommandAsync();

    /// <summary>
    /// 软删除本人便签中不再引用的附件
    /// </summary>
    /// <param name="ids">已由服务端核实的附件标识</param>
    /// <returns>更新任务</returns>
    public Task<int> RemoveFilesAsync(long[] ids) => Db.Updateable<NoteAttachment>().SetColumns(x => new NoteAttachment
        { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = current.Id })
        .Where(x => ids.Contains(x.Id) && !x.IsDeleted).ExecuteCommandAsync();

    /// <summary>
    /// 查询本人有效便签本
    /// </summary>
    /// <returns>限定归属的查询</returns>
    private ISugarQueryable<PersonalNotebook> Books() => Db.Queryable<PersonalNotebook>()
        .Where(x => !x.IsDeleted && (x.CreatedByUserId == reader.UserId && (!x.IsShared || !reader.ViewingOthers)
            || x.IsShared && !reader.ViewingOthers && SqlFunc.Subqueryable<NoteBookMember>()
                .Where(m => m.NotebookId == x.Id && m.UserId == reader.UserId && !m.IsDeleted && m.Status == "active").Any()));

    public Task<PersonalNotebook?> FindBookForSharingAsync(long id) => Db.Queryable<PersonalNotebook>()
        .Where(x => x.Id == id && !x.IsDeleted).FirstAsync()!;

    public Task<int> MarkSharedAsync(long id, long owner) => Db.Updateable<PersonalNotebook>().SetColumns(x => x.IsShared == true)
        .Where(x => x.Id == id && !x.IsDeleted && !x.IsShared && x.CreatedByUserId == owner).ExecuteCommandAsync();

    /// <summary>
    /// 读取本人便签本及聚合数量 不读取正文
    /// </summary>
    /// <returns>便签本和各本统计</returns>
    public async Task<object> NotebooksAsync()
    {
        var books = await Books().OrderBy(x => x.CreatedAt).ToListAsync();
        foreach (var book in books) BaseRepository<PersonalNotebook>.NormalizeUtc(book);
        var counts = await Owned().GroupBy(x => x.NotebookId)
            .Select(x => new { NotebookId = x.NotebookId, Count = SqlFunc.AggregateCount(x.Id), Latest = SqlFunc.AggregateMax(x.UpdatedAt ?? x.CreatedAt) }).ToListAsync();
        return new { books, counts = counts.Select(x => new { x.NotebookId, x.Count, Latest = UtcTime.FromDatabase(x.Latest) }).ToArray() };
    }

    /// <summary>
    /// 读取本人指定便签本
    /// </summary>
    /// <param name="id">便签本标识</param>
    /// <returns>便签本或空值</returns>
    public async Task<PersonalNotebook?> FindNotebookAsync(long id) => BaseRepository<PersonalNotebook>.NormalizeUtc(await Books().Where(x => x.Id == id).FirstAsync());

    /// <summary>
    /// 保存服务端已校验归属的便签本
    /// </summary>
    /// <param name="book">新内容</param>
    /// <param name="version">原版本 新建为空</param>
    /// <returns>受影响行数</returns>
    public Task<int> SaveNotebookAsync(PersonalNotebook book, DateTime? version) => version == null
        ? Db.Insertable(book).ExecuteCommandAsync()
        : Db.Updateable(book).UpdateColumns(x => new { x.Name, x.Icon, x.IsDeleted, x.UpdatedAt, x.UpdateByUserId })
            .Where(x => x.Id == book.Id && !x.IsDeleted && x.CreatedByUserId == current.Id && x.UpdatedAt == version).ExecuteCommandAsync();

    /// <summary>
    /// 检查当前便签本是否仍含有效记录
    /// </summary>
    /// <param name="id">便签本标识</param>
    /// <returns>是否非空</returns>
    public Task<bool> HasUnassignedNotesAsync() => Db.Queryable<PersonalNote>()
        .Where(x => !x.IsDeleted && x.NotebookId == null && x.CreatedByUserId == current.Id).AnyAsync();

    public Task<bool> HasPrivateNotebookAsync(string? name = null) => Db.Queryable<PersonalNotebook>()
        .Where(x => !x.IsDeleted && x.CreatedByUserId == current.Id)
        .WhereIF(name != null, x => x.Name == name).AnyAsync();

    public Task<int> FileUnassignedNotesAsync(long notebookId, DateTime now) =>
        Db.Updateable<PersonalNote>()
            .SetColumns(x => new PersonalNote { NotebookId = notebookId, UpdatedAt = now, UpdateByUserId = current.Id })
            .Where(x => !x.IsDeleted && x.NotebookId == null && x.CreatedByUserId == current.Id)
            .ExecuteCommandAsync();

    public Task<bool> NotebookHasNotesAsync(long id) => Owned().Where(x => x.NotebookId == id).AnyAsync();

    /// <summary>
    /// 分页查询本人便签本 默认本作为固定零标识选项参与分页和回显
    /// </summary>
    /// <param name="input">搜索 分页及已选编码</param>
    /// <returns>只包含标识和名称的选项</returns>
    public async Task<DorpOption[]> NotebookDorpAsync(DorpQuery input)
    {
        var defaultName = ApiMessages.Text("默认便签本");
        var keyword = input.Keyword ?? "";
        var query = Books();
        var includeDefault = input.Ids.Length == 0 && defaultName.Contains(keyword, StringComparison.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(input.Code))
        {
            if (!long.TryParse(input.Code, out var id) || id < 0) return [];
            if (id == 0) return [new DorpOption(0, "0", defaultName)];
            query = query.Where(x => x.Id == id);
            includeDefault = false;
        }
        query = query.WhereIF(input.Ids.Length > 0, x => input.Ids.Contains(x.Id)).WhereIF(keyword.Length > 0, x => x.Name.Contains(keyword));
        var offset = (input.Page - 1) * input.PageSize;
        var take = input.PageSize - (includeDefault && offset == 0 ? 1 : 0);
        var rows = take == 0 ? [] : await query.OrderBy(x => x.CreatedAt).OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.Name }).Skip(Math.Max(0, offset - (includeDefault ? 1 : 0))).Take(take).ToListAsync();
        var result = rows.Select(x => new DorpOption(x.Id, x.Id.ToString(), x.Name)).ToList();
        if (includeDefault && offset == 0) result.Insert(0, new DorpOption(0, "0", defaultName));
        return result.ToArray();
    }

    /// <summary>
    /// 固定账号边界读取历史 包含已删除便签的快照
    /// </summary>
    /// <returns>只读历史查询</returns>
    private ISugarQueryable<PersonalNoteHistory> History() => Db.Queryable<PersonalNoteHistory>()
        .Where(x => !x.IsDeleted && x.CreatedByUserId == reader.UserId
            && !SqlFunc.Subqueryable<PersonalNotebook>().Where(b => b.Id == x.NotebookId && b.IsShared
                && (reader.ViewingOthers || b.CreatedByUserId != reader.UserId && !SqlFunc.Subqueryable<NoteBookMember>()
                    .Where(m => m.NotebookId == b.Id && m.UserId == reader.UserId && !m.IsDeleted && m.Status == "active").Any())).Any());

    /// <summary>
    /// 检查本人便签是否已有版本记录
    /// </summary>
    /// <param name="noteId">便签标识</param>
    /// <returns>是否已有历史</returns>
    public Task<bool> HasHistoryAsync(long noteId) => History().Where(x => x.NoteId == noteId).AnyAsync();

    /// <summary>
    /// 写入已由业务赋予归属的快照 不提供修改和删除入口
    /// </summary>
    /// <param name="history">完整快照</param>
    /// <returns>写入任务</returns>
    public Task<int> InsertHistoryAsync(PersonalNoteHistory history) => Db.Insertable(history).ExecuteCommandAsync();

    /// <summary>
    /// 分页读取历史摘要 不加载正文与附件快照
    /// </summary>
    /// <param name="input">固定字段筛选</param>
    /// <param name="predicate">通过统一查询白名单编译的条件</param>
    /// <returns>摘要和总数</returns>
    public async Task<(List<PersonalNoteHistory> Items, int Total)> HistoryAsync(NoteHistoryQuery input, Expression<Func<PersonalNoteHistory, bool>>? predicate)
    {
        var keyword = input.Keyword?.Trim() ?? "";
        var query = History().WhereIF(input.NoteId != null, x => x.NoteId == input.NoteId)
            .WhereIF(input.NotebookId == 0, x => x.NotebookId == null)
            .WhereIF(input.NotebookId > 0, x => x.NotebookId == input.NotebookId)
            .WhereIF(input.From.HasValue, x => x.CreatedAt >= input.From!.Value)
            .WhereIF(input.Until.HasValue, x => x.CreatedAt < input.Until!.Value)
            .WhereIF(keyword.Length > 0, x => x.Title.Contains(keyword) || x.Content.Contains(keyword) || x.Tags.Contains(keyword));
        if (predicate != null) query = query.Where(predicate);
        var total = await query.CountAsync();
        var items = await query.OrderBy(x => x.CreatedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc)
            .Select(x => new PersonalNoteHistory { Id = x.Id, NoteId = x.NoteId, NotebookId = x.NotebookId, NotebookName = x.NotebookName,
                PreviousNotebookName = x.PreviousNotebookName, Title = x.Title, Operation = x.Operation, CreatedAt = x.CreatedAt, VersionAt = x.VersionAt })
            .ToPageListAsync(input.Page, input.PageSize);
        foreach (var item in items)
        {
            BaseRepository<PersonalNoteHistory>.NormalizeUtc(item);
            item.VersionAt = UtcTime.FromDatabase(item.VersionAt);
        }
        return (items, total);
    }

    /// <summary>
    /// 按本人边界读取单个完整快照 不依赖原便签是否已删除
    /// </summary>
    /// <param name="id">历史标识</param>
    /// <returns>完整快照或空值</returns>
    public async Task<PersonalNoteHistory?> PreviousHistoryAsync(PersonalNoteHistory item)
    {
        // 先找实际的上一版本，再按现有历史权限读取；不跳过不可访问的中间版本。
        var id = await Db.Queryable<PersonalNoteHistory>()
            .Where(x => !x.IsDeleted && x.NoteId == item.NoteId
                && (x.CreatedAt < item.CreatedAt || x.CreatedAt == item.CreatedAt && x.Id < item.Id))
            .OrderBy(x => x.CreatedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc)
            .Select(x => x.Id).FirstAsync();
        return id == 0 ? null : await HistoryDetailAsync(id);
    }

    public async Task<PersonalNoteHistory?> HistoryDetailAsync(long id)
    {
        var item = BaseRepository<PersonalNoteHistory>.NormalizeUtc(await History().Where(x => x.Id == id).FirstAsync());
        if (item != null) item.VersionAt = UtcTime.FromDatabase(item.VersionAt);
        return item;
    }
}
