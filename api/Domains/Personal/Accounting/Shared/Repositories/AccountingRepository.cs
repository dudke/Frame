// 页面路由 /personal/accounting/accounts
// 页面路由 /personal/accounting/categories
// 页面路由 /personal/accounting/currencies
// 页面路由 /personal/accounting/entries
// 页面路由 /personal/accounting/overview
// 页面路由 /personal/accounting/templates
using API.Authentication.Services;
using API.Common.Entities;
using API.Common.Repositories;
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Entities;
using API.Infrastructure;
using API.Domains.Personal.Services;
using API.Tools.Common;
using SqlSugar;

namespace API.Domains.Personal.Repositories;

/// <summary>
/// 平台库记账仓储 按账号或有效共享空间成员关系限定访问
/// </summary>
/// <param name="connections">组织连接</param>
/// <param name="current">当前身份</param>
/// <param name="reader">已授权的读取对象</param>
public sealed class AccountingRepository(DatabaseConnections connections, CurrentUser current, PersonalReadService reader)
{
    /// <summary>
    /// 平台个人数据数据库
    /// </summary>
    private SqlSugarClient Db => connections.Catalog;
    /// <summary>检查账本是否被任何流水引用，包括已软删除的历史流水。</summary>
    public Task<bool> AccountHasEntriesAsync(long accountId) => Db.Queryable<AccountingEntry>()
        .Where(x => x.AccountId == accountId || x.ToAccountId == accountId).AnyAsync();
    /// <summary>
    /// 构造本人查询 可在幂等检查时读取软删除记录
    /// </summary>
    /// <typeparam name="T">记账实体</typeparam>
    /// <param name="includeDeleted">是否包含已删除记录</param>
    /// <returns>受限查询</returns>
    public ISugarQueryable<T> Owned<T>(bool includeDeleted = false) where T : BaseEntity, new()
    {
        var owner = reader.UserId;
        if (typeof(T) == typeof(PersonalAccount)) return (ISugarQueryable<T>)(object)Db.Queryable<PersonalAccount>().Where(x =>
            x.SharedSpaceId == null && x.CreatedByUserId == owner || x.SharedSpaceId != null && owner == current.Id && SqlFunc.Subqueryable<AccountingLedgerMember>()
                .Where(m => m.SpaceId == x.SharedSpaceId && m.UserId == owner && (m.Status == "active" || m.Status == "ended") && !m.IsDeleted && SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == m.SpaceId && !s.IsDeleted).Any()).Any()).WhereIF(!includeDeleted, x => !x.IsDeleted);
        if (typeof(T) == typeof(AccountingCategory)) return (ISugarQueryable<T>)(object)Db.Queryable<AccountingCategory>().Where(x =>
            x.SharedSpaceId == null && x.CreatedByUserId == owner || x.SharedSpaceId != null && owner == current.Id && SqlFunc.Subqueryable<AccountingLedgerMember>()
                .Where(m => m.SpaceId == x.SharedSpaceId && m.UserId == owner && (m.Status == "active" || m.Status == "ended") && !m.IsDeleted && SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == m.SpaceId && !s.IsDeleted).Any()).Any()).WhereIF(!includeDeleted, x => !x.IsDeleted);
        if (typeof(T) == typeof(AccountingEntry)) return (ISugarQueryable<T>)(object)Db.Queryable<AccountingEntry>().Where(x =>
            x.SharedSpaceId == null && x.CreatedByUserId == owner || x.SharedSpaceId != null && owner == current.Id && SqlFunc.Subqueryable<AccountingLedgerMember>()
                .Where(m => m.SpaceId == x.SharedSpaceId && m.UserId == owner && (m.Status == "active" || m.Status == "ended") && !m.IsDeleted && SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == m.SpaceId && !s.IsDeleted).Any()).Any()).WhereIF(!includeDeleted, x => !x.IsDeleted);
        if (typeof(T) == typeof(AccountingAttachment)) return (ISugarQueryable<T>)(object)Db.Queryable<AccountingAttachment>().Where(x => SqlFunc.Subqueryable<AccountingEntry>()
            .Where(e => e.Id == x.EntryId && !e.IsDeleted && (e.SharedSpaceId == null && e.CreatedByUserId == owner || e.SharedSpaceId != null && owner == current.Id && SqlFunc.Subqueryable<AccountingLedgerMember>()
                .Where(m => m.SpaceId == e.SharedSpaceId && m.UserId == owner && (m.Status == "active" || m.Status == "ended") && !m.IsDeleted && SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == m.SpaceId && !s.IsDeleted).Any()).Any())).Any()).WhereIF(!includeDeleted, x => !x.IsDeleted);
        return Db.Queryable<T>().Where(x => x.CreatedByUserId == owner).WhereIF(!includeDeleted, x => !x.IsDeleted);
    }
    /// <summary>记账：查询当前可见分类。</summary>
    /// <param name="includeDeleted">是否包含已删除记录。</param>
    /// <returns>操作结果。</returns>
    public ISugarQueryable<AccountingCategory> VisibleCategories(bool includeDeleted = false) => Owned<AccountingCategory>(includeDeleted);
    /// <summary>记账：读取只读共享空间。</summary>
    /// <param name="spaces">共享空间标识集合。</param>
    /// <returns>操作结果。</returns>
    public Task<List<long>> ReadOnlySpacesAsync(long[]? spaces = null) => Db.Queryable<AccountingLedgerSpace>().Where(x => !x.IsDeleted && x.EndedAt != null
        && SqlFunc.Subqueryable<AccountingLedgerMember>().Where(m => m.SpaceId == x.Id && m.UserId == current.Id && !m.IsDeleted && m.Status == "ended").Any())
        .WhereIF(spaces != null, x => spaces!.Contains(x.Id)).Select(x => x.Id).ToListAsync();
    /// <summary>记账：复制记账分类。</summary>
    /// <param name="categoryId">分类标识。</param>
    /// <param name="space">共享空间标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<long> CopyCategoryAsync(long categoryId, long space)
    {
        if (!await Db.Queryable<AccountingLedgerSpace>().Where(x => x.Id == space && !x.IsDeleted && x.EndedAt == null).AnyAsync() || !await Db.Queryable<AccountingLedgerMember>().Where(x => x.SpaceId == space && x.UserId == current.Id && !x.IsDeleted && x.Status == "active").AnyAsync()) throw new BusinessException("没有该操作的权限", HttpStatusCode.Forbidden);
        var category = await Owned<AccountingCategory>(true).Where(x => x.Id == categoryId).FirstAsync() ?? throw new BusinessException("分类不可用");
        if (category.SharedSpaceId == space) return category.Id;
        if (category.SharedSpaceId != null) throw new BusinessException("分类不属于此共享账本");
        var copy = await Db.Queryable<AccountingCategory>().Where(x => x.SharedSpaceId == space && x.SourceCategoryId == categoryId).FirstAsync();
        if (copy != null) return copy.Id;
        var parent = category.ParentId is long pid ? await CopyCategoryAsync(pid, space) : (long?)null;
        var row = new AccountingCategory { Name = category.Name, Kind = category.Kind, ParentId = parent, SharedSpaceId = space, SourceCategoryId = category.Id, IsDeleted = category.IsDeleted,
            CreatedByUserId = current.Id, UpdateByUserId = current.Id, UpdatedAt = DateTime.UtcNow };
        await Db.Insertable(row).ExecuteCommandAsync(); return row.Id;
    }
    /// <summary>记账：读取幂等请求记录。</summary>
    /// <param name="key">存储键。</param>
    /// <returns>操作结果。</returns>
    public async Task<AccountingEntry?> RequestAsync(string key)
    {
        var row = await Db.Queryable<AccountingEntry>().Where(x => x.CreatedByUserId == current.Id && x.ClientRequestId == key).FirstAsync();
        if (row != null && !await Owned<AccountingEntry>(true).Where(x => x.Id == row.Id).AnyAsync()) throw new BusinessException("记账请求标识已用于不再可访问的共享记录", HttpStatusCode.Conflict);
        return BaseRepository<AccountingEntry>.NormalizeUtc(row);
    }
    /// <summary>记账：读取共享空间成员标识。</summary>
    /// <param name="spaces">共享空间标识集合。</param>
    /// <returns>操作结果。</returns>
    public Task<List<long>> MemberIdsAsync(long[] spaces) => Db.Queryable<AccountingLedgerMember>().Where(x => spaces.Contains(x.SpaceId) && x.Status == "active" && !x.IsDeleted).Select(x => x.UserId).ToListAsync();
    /// <summary>记账：读取账户名称映射。</summary>
    /// <param name="ids">标识列表。</param>
    /// <returns>操作结果。</returns>
    public Task<List<API.Domains.SystemManagement.Entities.User>> NamesAsync(long[] ids) => ids.Length == 0
        ? Task.FromResult(new List<API.Domains.SystemManagement.Entities.User>())
        : Db.Queryable<API.Domains.SystemManagement.Entities.User>().Where(x => ids.Contains(x.Id)).Select(x => new API.Domains.SystemManagement.Entities.User { Id = x.Id, DisplayName = x.DisplayName }).ToListAsync();
    /// <summary>
    /// 构造列表与导出相同筛选
    /// </summary>
    /// <param name="q">筛选</param>
    /// <returns>未分页流水</returns>
    public ISugarQueryable<AccountingEntry> Filtered(AccountingQuery q)
    {
        var predicate = FieldCatalog.Predicate<AccountingEntry>(q.Filters, current.Options, definitions: AccountingFields.Entries);
        return Owned<AccountingEntry>().WhereIF(predicate is not null, predicate!)
        .WhereIF(!string.IsNullOrEmpty(q.Keyword), x => x.Remark.Contains(q.Keyword!) || x.Merchant.Contains(q.Keyword!) || x.Tags.Contains(q.Keyword!))
        .WhereIF(q.WithAttachments, x => SqlFunc.Subqueryable<AccountingAttachment>().Where(a => !a.IsDeleted && a.EntryId == x.Id
            ).Any())
        .WhereIF(!string.IsNullOrEmpty(q.Kind), x => x.Kind == q.Kind)
        .WhereIF(q.AccountId.HasValue, x => x.AccountId == q.AccountId || x.ToAccountId == q.AccountId)
        .WhereIF(q.CategoryId.HasValue, x => x.CategoryId == q.CategoryId)
        .WhereIF(q.From.HasValue, x => x.OccurredAt >= q.From!.Value)
        .WhereIF(q.Until.HasValue, x => x.OccurredAt < q.Until!.Value)
        .WhereIF(q.Amount.HasValue, x => x.Amount == q.Amount!.Value)
        .WhereIF(q.Minimum.HasValue, x => x.Amount >= q.Minimum!.Value)
        .WhereIF(q.Maximum.HasValue, x => x.Amount <= q.Maximum!.Value);
    }
    /// <summary>
    /// 读取单条本人记录并恢复 UTC 标记
    /// </summary>
    /// <typeparam name="T">实体</typeparam>
    /// <param name="id">主键</param>
    /// <returns>记录或空值</returns>
    public async Task<T?> FindAsync<T>(long id) where T : BaseEntity, new() => BaseRepository<T>.NormalizeUtc(await Owned<T>().Where(x => x.Id == id).FirstAsync());
    /// <summary>
    /// 插入服务端赋予归属的记录
    /// </summary>
    /// <typeparam name="T">实体</typeparam>
    /// <param name="row">记录</param>
    /// <returns>写入数量</returns>
    public async Task<int> InsertAsync<T>(T row) where T : BaseEntity, new()
    {
        await EnsureWritableAsync(row);
        return await Db.Insertable(row).ExecuteCommandAsync();
    }
    /// <summary>记账：校验记录的写入权限。</summary>
    /// <param name="row">数据记录。</param>
    public async Task EnsureWritableAsync(BaseEntity row)
    {
        var space = row switch { PersonalAccount account => account.SharedSpaceId, AccountingEntry entry => entry.SharedSpaceId, AccountingCategory category => category.SharedSpaceId, _ => null };
        if (row is AccountingAttachment attachment)
            space = (await Owned<AccountingEntry>().Where(x => x.Id == attachment.EntryId).FirstAsync() ?? throw new BusinessException("记账记录不存在")).SharedSpaceId;
        if (reader.ViewingOthers || space is long id && (!await Db.Queryable<AccountingLedgerSpace>().Where(x => x.Id == id && !x.IsDeleted && x.EndedAt == null).AnyAsync()
            || !await Db.Queryable<AccountingLedgerMember>().Where(x => x.SpaceId == id && x.UserId == current.Id && x.Status == "active" && !x.IsDeleted).AnyAsync()))
            throw new BusinessException("没有该操作的权限", HttpStatusCode.Forbidden);
    }
    /// <summary>
    /// 在调用方事务中批量建立已赋予本人归属的初始记录
    /// </summary>
    /// <typeparam name="T">记账实体</typeparam>
    /// <param name="rows">服务端生成的初始记录</param>
    /// <returns>插入数量</returns>
    public Task<int> InsertManyAsync<T>(List<T> rows) where T : BaseEntity, new() => Db.Insertable(rows).ExecuteCommandAsync();
    /// <summary>
    /// 带归属和原版本更新记录 包含软删除
    /// </summary>
    /// <typeparam name="T">实体</typeparam>
    /// <param name="row">服务端完整记录</param>
    /// <param name="version">旧版本</param>
    /// <returns>受影响数量</returns>
    public async Task<int> UpdateAsync<T>(T row, DateTime? version) where T : BaseEntity, new()
    {
        if (reader.ViewingOthers || !await Owned<T>().Where(x => x.Id == row.Id).AnyAsync()) throw new BusinessException("记账记录不存在", HttpStatusCode.NotFound);
        await EnsureWritableAsync(row);
        return await Db.Updateable(row).Where(x => x.Id == row.Id && !x.IsDeleted && x.UpdatedAt == version).ExecuteCommandAsync();
    }
}
