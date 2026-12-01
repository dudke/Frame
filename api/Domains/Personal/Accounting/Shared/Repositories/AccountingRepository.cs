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
    /// <summary>检查账本是否被有效流水引用。</summary>
    public Task<bool> AccountHasEntriesAsync(long accountId) => Db.Queryable<AccountingEntry>()
        .Where(x => !x.IsDeleted && (x.AccountId == accountId || x.ToAccountId == accountId)).AnyAsync();

    /// <summary>合并正常流水和通过共享账本看到的历史转账摘要。</summary>
    public ISugarQueryable<AccountingEntry> ReadableEntries()
    {
        var owned = Owned<AccountingEntry>();
        if (reader.ViewingOthers) return owned;

        var sharedAccounts = Owned<PersonalAccount>().Where(x => x.SharedSpaceId != null)
            .Select(x => new { x.Id }).MergeTable();
        var summaries = Db.Queryable<AccountingEntry>()
            .LeftJoin(sharedAccounts, (entry, source) => entry.AccountId == source.Id)
            .LeftJoin(sharedAccounts, (entry, source, destination) => entry.ToAccountId == destination.Id)
            .Where((entry, source, destination) => !entry.IsDeleted && entry.Kind == "transfer"
                && entry.SharedSpaceId == null && entry.CreatedByUserId != current.Id
                && (SqlFunc.IsNull(source.Id, 0L) != 0 || SqlFunc.IsNull(destination.Id, 0L) != 0))
            .Select<AccountingEntry>(
                "entry.id, entry.kind, entry.amount, entry.currency, entry.base_amount AS baseamount, 0 AS exchangerate, " +
                "COALESCE(source.id, 0) AS accountid, destination.id AS toaccountid, entry.occurred_at AS occurredat, entry.occurred_at AS createdat, " +
                "'' AS remark, '' AS content, '' AS merchant, '' AS tags, '' AS capturefingerprint, '' AS source, '' AS clientrequestid, " +
                "false AS isdeleted, CAST(NULL AS bigint) AS categoryid, CAST(NULL AS bigint) AS createdbyuserid, " +
                "CAST(NULL AS bigint) AS updatebyuserid, CAST(NULL AS timestamptz) AS updatedat, " +
                "CAST(NULL AS bigint) AS sharedspaceid, CAST(NULL AS bigint) AS organizationid");
        var full = owned.Select(entry => new AccountingEntry
        {
            Id = entry.Id, Kind = entry.Kind, Amount = entry.Amount, Currency = entry.Currency,
            BaseAmount = entry.BaseAmount, ExchangeRate = entry.ExchangeRate,
            AccountId = entry.AccountId, ToAccountId = entry.ToAccountId,
            OccurredAt = entry.OccurredAt, CreatedAt = entry.CreatedAt,
            Remark = entry.Remark, Content = entry.Content, Merchant = entry.Merchant, Tags = entry.Tags,
            CaptureFingerprint = entry.CaptureFingerprint, Source = entry.Source,
            ClientRequestId = entry.ClientRequestId, IsDeleted = entry.IsDeleted,
            CategoryId = entry.CategoryId, CreatedByUserId = entry.CreatedByUserId,
            UpdateByUserId = entry.UpdateByUserId, UpdatedAt = entry.UpdatedAt,
            SharedSpaceId = entry.SharedSpaceId, OrganizationId = entry.OrganizationId
        });
        // SqlSugar uses CLR names for UNION projections; restore the entity column names before filtering.
        return Db.UnionAll(full, summaries).Select<AccountingEntry>(
            "id, kind, amount, currency, baseamount AS base_amount, exchangerate AS exchange_rate, " +
            "accountid AS account_id, toaccountid AS to_account_id, occurredat AS occurred_at, createdat AS created_at, " +
            "remark, content, merchant, tags, capturefingerprint AS capture_fingerprint, source, clientrequestid AS client_request_id, " +
            "isdeleted AS is_deleted, categoryid AS category_id, createdbyuserid AS created_by_user_id, " +
            "updatebyuserid AS update_by_user_id, updatedat AS updated_at, sharedspaceid AS shared_space_id, organizationid AS organization_id"
        ).MergeTable();
    }

    /// <summary>共享账本关联的原始私人转账不可编辑或删除。</summary>
    public Task<bool> IsSharedHistoricalTransferAsync(AccountingEntry entry) =>
        entry.Kind != "transfer" || entry.SharedSpaceId != null
            ? Task.FromResult(false)
            : Db.Queryable<PersonalAccount>().Where(x => x.SharedSpaceId != null
                && (x.Id == entry.AccountId || x.Id == entry.ToAccountId)).AnyAsync();

    /// <summary>检查原始流水是否已经通过账本共享。</summary>
    public async Task EnsureHistoricalTransferWritableAsync(AccountingEntry entry)
    {
        if (await IsSharedHistoricalTransferAsync(entry))
            throw new BusinessException("共享账本关联的历史转账只能查看", HttpStatusCode.Forbidden);
    }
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
                .Where(m => m.SpaceId == x.SharedSpaceId && m.UserId == owner && (m.Status == "active" || m.Status == "ended" && SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == m.SpaceId && s.OwnerUserId == owner && !s.IsDeleted).Any()) && !m.IsDeleted && SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == m.SpaceId && !s.IsDeleted).Any()).Any()).WhereIF(!includeDeleted, x => !x.IsDeleted);
        if (typeof(T) == typeof(AccountingEntry)) return (ISugarQueryable<T>)(object)Db.Queryable<AccountingEntry>().Where(x =>
            x.SharedSpaceId == null && x.CreatedByUserId == owner || x.SharedSpaceId != null && owner == current.Id && SqlFunc.Subqueryable<AccountingLedgerMember>()
                .Where(m => m.SpaceId == x.SharedSpaceId && m.UserId == owner && (m.Status == "active" || m.Status == "ended" && SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == m.SpaceId && s.OwnerUserId == owner && !s.IsDeleted).Any()) && !m.IsDeleted && SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == m.SpaceId && !s.IsDeleted).Any()).Any()).WhereIF(!includeDeleted, x => !x.IsDeleted);
        if (typeof(T) == typeof(AccountingAttachment)) return (ISugarQueryable<T>)(object)Db.Queryable<AccountingAttachment>().Where(x => SqlFunc.Subqueryable<AccountingEntry>()
            .Where(e => e.Id == x.EntryId && !e.IsDeleted && (e.SharedSpaceId == null && e.CreatedByUserId == owner || e.SharedSpaceId != null && owner == current.Id && SqlFunc.Subqueryable<AccountingLedgerMember>()
                .Where(m => m.SpaceId == e.SharedSpaceId && m.UserId == owner && (m.Status == "active" || m.Status == "ended" && SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == m.SpaceId && s.OwnerUserId == owner && !s.IsDeleted).Any()) && !m.IsDeleted && SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == m.SpaceId && !s.IsDeleted).Any()).Any())).Any()).WhereIF(!includeDeleted, x => !x.IsDeleted);
        return Db.Queryable<T>().Where(x => x.CreatedByUserId == owner).WhereIF(!includeDeleted, x => !x.IsDeleted);
    }
    /// <summary>记账：查询当前可见分类。</summary>
    /// <param name="includeDeleted">是否包含已删除记录。</param>
    /// <returns>操作结果。</returns>
    public ISugarQueryable<AccountingCategory> VisibleCategories(bool includeDeleted = false)
    {
        if (reader.ViewingOthers) return Owned<AccountingCategory>(includeDeleted);
        var actor = current.Id;
        return Db.Queryable<AccountingCategory>().Where(c => c.CreatedByUserId == actor
            || SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => !s.IsDeleted && (s.OwnerUserId == actor
                || s.EndedAt == null && SqlFunc.Subqueryable<AccountingLedgerMember>()
                    .Where(m => m.SpaceId == s.Id && m.UserId == actor && m.Status == "active" && !m.IsDeleted).Any())
                && (s.OwnerUserId == c.CreatedByUserId || SqlFunc.Subqueryable<AccountingEntry>()
                    .Where(e => e.SharedSpaceId == s.Id && !e.IsDeleted && (e.CategoryId == c.Id
                        || SqlFunc.Subqueryable<AccountingCategory>().Where(child => child.Id == e.CategoryId && child.ParentId == c.Id).Any())).Any())).Any())
            .WhereIF(!includeDeleted, c => !c.IsDeleted);
    }

    /// <summary>校验分类可用于目标账本。</summary>
    public Task<bool> CanUseCategoryAsync(AccountingCategory category, long? space) =>
        category.CreatedByUserId == current.Id ? Task.FromResult(true)
        : space is not long id ? Task.FromResult(false)
        : Db.Queryable<AccountingLedgerSpace>().Where(s => s.Id == id && !s.IsDeleted
            && (s.OwnerUserId == current.Id || s.EndedAt == null && SqlFunc.Subqueryable<AccountingLedgerMember>()
                .Where(m => m.SpaceId == s.Id && m.UserId == current.Id && m.Status == "active" && !m.IsDeleted).Any())
            && (s.OwnerUserId == category.CreatedByUserId || SqlFunc.Subqueryable<AccountingEntry>()
                .Where(e => e.SharedSpaceId == s.Id && e.CategoryId == category.Id && !e.IsDeleted).Any())).AnyAsync();

    /// <summary>分类可能被创建者当前不可访问的共享流水引用。</summary>
    public Task<bool> CategoryHasEntriesAsync(long id) => Db.Queryable<AccountingEntry>()
        .Where(e => e.CategoryId == id && !e.IsDeleted).AnyAsync();

    /// <summary>有有效子分类时，记账必须选择具体子分类。</summary>
    public Task<bool> CategoryHasChildrenAsync(long id) => Db.Queryable<AccountingCategory>()
        .Where(c => c.ParentId == id && !c.IsDeleted).AnyAsync();
    /// <summary>批量检查历史转账涉及的账户是否已共享。</summary>
    public Task<List<long>> SharedAccountIdsAsync(long[] ids) => ids.Length == 0
        ? Task.FromResult(new List<long>())
        : Db.Queryable<PersonalAccount>().Where(x => x.SharedSpaceId != null && ids.Contains(x.Id)).Select(x => x.Id).ToListAsync();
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
        return ReadableEntries().WhereIF(predicate is not null, predicate!)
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
        if (reader.ViewingOthers || space is long id && (!await Db.Queryable<AccountingLedgerSpace>().Where(x => x.Id == id && !x.IsDeleted && (x.EndedAt == null || x.OwnerUserId == current.Id)).AnyAsync()
            || !await Db.Queryable<AccountingLedgerMember>().Where(x => x.SpaceId == id && x.UserId == current.Id && !x.IsDeleted
                && (x.Status == "active" || x.Status == "ended" && SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == x.SpaceId && s.OwnerUserId == current.Id && !s.IsDeleted).Any())).AnyAsync()))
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
