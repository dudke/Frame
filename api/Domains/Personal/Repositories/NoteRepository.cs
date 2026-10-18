using API.Authentication.Services;
using API.Domains.Configuration.Entities;
using API.Common.Repositories;
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Entities;
using API.Infrastructure;
using SqlSugar;

namespace API.Domains.Personal.Repositories;

/// <summary>
/// 个人便签仓储 所有查询及写入固定组织与创建者边界
/// </summary>
/// <param name="connections">组织数据库连接</param>
/// <param name="current">当前身份</param>
public sealed class NoteRepository(DatabaseConnections connections, CurrentUser current)
{
    /// <summary>
    /// 按当前实体和已授权组织取得数据库连接
    /// </summary>
    private SqlSugarClient Db => connections.Tenant;
    /// <summary>
    /// 构造仅限当前组织和本人且未删除的便签查询
    /// </summary>
    /// <returns>已固定组织与本人边界的查询</returns>
    private ISugarQueryable<PersonalNote> Owned() => Db.Queryable<PersonalNote>()
        .Where(x => !x.IsDeleted && x.OrganizationId == current.OrganizationId && x.CreatedByUserId == current.Id);
    /// <summary>
    /// 构造仅限当前组织和本人且未删除的附件查询
    /// </summary>
    /// <returns>已固定组织与本人边界的查询</returns>
    private ISugarQueryable<NoteAttachment> OwnedFiles() => Db.Queryable<NoteAttachment>()
        .Where(x => !x.IsDeleted && x.OrganizationId == current.OrganizationId && x.CreatedByUserId == current.Id);

    /// <summary>
    /// 按当前组织回显便签已使用的字典编码 停用值仍保留名称
    /// </summary>
    /// <param name="codes">已使用的标签编码</param>
    /// <returns>编码与显示名称</returns>
    public async Task<Dictionary<string, string>> TagNamesAsync(string[] codes)
    {
        if (codes.Length == 0) return [];
        var names = await Db.Queryable<DictionaryItem>()
            .Where(x => !x.IsDeleted && x.OrganizationId == current.OrganizationId && x.Type == "note_label" && codes.Contains(x.Code))
            .Select(x => new { x.Code, x.Name }).ToListAsync();
        return names.ToDictionary(x => x.Code, x => x.Name);
    }

    /// <summary>
    /// 校验新增标签来自当前组织启用的便签字典
    /// </summary>
    /// <param name="codes">本次新增的标签编码</param>
    /// <returns>所有编码均可选</returns>
    public async Task<bool> ValidTagsAsync(string[] codes)
    {
        if (codes.Length == 0) return true;
        return await Db.Queryable<DictionaryItem>()
            .Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == current.OrganizationId && x.Type == "note_label" && codes.Contains(x.Code)
                && SqlFunc.Subqueryable<DictionaryType>().Where(t => !t.IsDeleted && t.Enabled && t.OrganizationId == current.OrganizationId && t.Code == x.Type).Any())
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
        var notes = await Filtered(input ?? new NoteQuery()).Take(maximum + 1).ToListAsync();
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
        var tag = "|" + input.Tag + "|";
        var query = Owned().WhereIF(keyword.Length > 0, x => x.Title.Contains(keyword) || x.Content.Contains(keyword)
            || x.Tags.Contains(keyword) || SqlFunc.Subqueryable<NoteAttachment>().Where(a => !a.IsDeleted && a.NoteId == x.Id
                && a.OrganizationId == current.OrganizationId && a.CreatedByUserId == current.Id && a.FileName.Contains(keyword)).Any())
            .WhereIF(!string.IsNullOrEmpty(input.Tag), x => x.Tags.Contains(tag))
            .WhereIF(input.PinnedOnly, x => x.IsPinned)
            .WhereIF(input.From.HasValue, x => x.CreatedAt >= input.From!.Value)
            .WhereIF(input.Until.HasValue, x => x.CreatedAt < input.Until!.Value)
            .WhereIF(input.WithAttachments, x => SqlFunc.Subqueryable<NoteAttachment>().Where(a => !a.IsDeleted && a.NoteId == x.Id
                && a.OrganizationId == current.OrganizationId && a.CreatedByUserId == current.Id).Any());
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
            .Select(x => new PersonalNote { Id = x.Id, Title = x.Title, Content = x.Content.Substring(0, 360), Tags = x.Tags,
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
    public Task<List<NoteAttachment>> FilesAsync(long[] ids) => OwnedFiles().Where(x => ids.Contains(x.NoteId)).OrderBy(x => x.CreatedAt).ToListAsync();

    /// <summary>
    /// 读取本人附件 文件下载还需校验关联便签存在
    /// </summary>
    /// <param name="id">附件标识</param>
    /// <returns>附件或空值</returns>
    public Task<NoteAttachment?> FileAsync(long id) => OwnedFiles().Where(x => x.Id == id).FirstAsync()!;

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
        .UpdateColumns(x => new { x.Title, x.Content, x.Tags, x.IsPinned, x.IsDeleted, x.UpdatedAt, x.UpdateByUserId })
        .Where(x => x.Id == note.Id && !x.IsDeleted && x.OrganizationId == current.OrganizationId && x.CreatedByUserId == current.Id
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
        .Where(x => ids.Contains(x.Id) && x.OrganizationId == current.OrganizationId && x.CreatedByUserId == current.Id).ExecuteCommandAsync();
}
