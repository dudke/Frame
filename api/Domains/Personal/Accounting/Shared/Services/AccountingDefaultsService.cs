// 页面路由 /personal/accounting/accounts
// 页面路由 /personal/accounting/categories
// 页面路由 /personal/accounting/currencies
// 页面路由 /personal/accounting/entries
// 页面路由 /personal/accounting/overview
// 页面路由 /personal/accounting/templates
using API.Domains.Personal.Dtos;
using API.Authentication.Services;
using API.Common.Entities;
using API.Common.Repositories;
using API.Domains.Personal.Entities;
using API.Domains.Personal.Repositories;

namespace API.Domains.Personal.Services;

/// <summary>
/// 初始化本人记账配置和币种，不自动创建分类
/// </summary>
/// <param name="repository">本人边界仓储</param>
/// <param name="unit">组织事务</param>
/// <param name="current">当前身份</param>
/// <param name="reader">只读查看对象</param>
public sealed class AccountingDefaultsService(AccountingRepository repository, DatabaseUnitOfWork unit, CurrentUser current, PersonalReadService reader)
{
    /// <summary>
    /// 请求内复用初始化结果
    /// </summary>
    private Task<AccountingProfile>? pending;
    /// <summary>
    /// 确保默认数据只建立一次 请求内不重复执行
    /// </summary>
    /// <returns>个人默认账户配置</returns>
    public Task<AccountingProfile> EnsureAsync() => pending ??= ReadAsync();
    /// <summary>
    /// 已初始化的只读请求不进入写事务 仅首次初始化才申请本人锁
    /// </summary>
    /// <returns>已有配置或初始化结果</returns>
    private async Task<AccountingProfile> ReadAsync()
    {
        var profile = await repository.Owned<AccountingProfile>().FirstAsync();
        if (reader.ViewingOthers) return profile ?? new AccountingProfile();
        return profile ?? await InitializeAsync();
    }
    /// <summary>
    /// 按本人事务锁补齐初始数据 后续修改或删除不再覆盖
    /// </summary>
    /// <returns>初始化标记</returns>
    private Task<AccountingProfile> InitializeAsync() => unit.ExecuteAsync(async () =>
    {
        var profile = await repository.Owned<AccountingProfile>(true).FirstAsync();
        if (profile is not null) return profile;
        var currencies = await repository.Owned<AccountingCurrency>(true).ToListAsync();
        var missing = AccountingCurrencies.Options.Where(option => currencies.All(x => x.Code != option.Code))
            .Select(option => Create(new AccountingCurrency { Code = option.Code, Name = option.Name, Decimals = option.Decimals, ExchangeRate = option.ExchangeRate })).ToList();
        if (missing.Count > 0) await repository.InsertManyAsync(missing);
        if (profile is null)
        {
            profile = Create(new AccountingProfile());
            await repository.InsertAsync(profile);
        }
        return profile;
    }, "accounting:platform", catalog: true);
    /// <summary>
    /// 为初始记录设置微秒精度审计和当前归属
    /// </summary>
    /// <typeparam name="T">记账实体</typeparam>
    /// <param name="row">初始业务内容</param>
    /// <returns>受本人边界约束的实体</returns>
    private T Create<T>(T row) where T : BaseEntity
    {
        row.OrganizationId = null; row.CreatedByUserId = current.Id; row.UpdateByUserId = current.Id;
        row.CreatedAt = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc); row.UpdatedAt = row.CreatedAt; return row;
    }
}
