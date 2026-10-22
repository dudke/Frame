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
/// 个人记账仓储 固定当前组织及本人边界
/// </summary>
/// <param name="connections">组织连接</param>
/// <param name="current">当前身份</param>
/// <param name="reader">已授权的读取对象</param>
public sealed class AccountingRepository(DatabaseConnections connections, CurrentUser current, PersonalReadService reader)
{
    /// <summary>
    /// 当前组织数据库
    /// </summary>
    private SqlSugarClient Db => connections.Tenant;
    /// <summary>
    /// 构造本人查询 可在幂等检查时读取软删除记录
    /// </summary>
    /// <typeparam name="T">记账实体</typeparam>
    /// <param name="includeDeleted">是否包含已删除记录</param>
    /// <returns>受限查询</returns>
    public ISugarQueryable<T> Owned<T>(bool includeDeleted = false) where T : BaseEntity, new() => Db.Queryable<T>()
        .Where(x => x.OrganizationId == current.OrganizationId && x.CreatedByUserId == reader.UserId)
        .WhereIF(!includeDeleted, x => !x.IsDeleted);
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
            && a.OrganizationId == current.OrganizationId && a.CreatedByUserId == x.CreatedByUserId).Any())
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
    public Task<int> InsertAsync<T>(T row) where T : BaseEntity, new() => Db.Insertable(row).ExecuteCommandAsync();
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
    public Task<int> UpdateAsync<T>(T row, DateTime? version) where T : BaseEntity, new() => Db.Updateable(row)
        .Where(x => x.Id == row.Id && !x.IsDeleted && x.OrganizationId == current.OrganizationId && x.CreatedByUserId == current.Id && x.UpdatedAt == version)
        .ExecuteCommandAsync();
}
