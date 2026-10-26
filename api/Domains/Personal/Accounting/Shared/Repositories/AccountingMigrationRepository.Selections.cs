using API.Common.Entities;
using API.Domains.Personal.Entities;
using API.Domains.Platform.Entities;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Personal.Repositories;

public sealed partial class AccountingMigrationRepository
{
    private bool SelectedDefault(BaseEntity row,string database)
    {
        var selected = row switch
        {
            AccountingProfile => configuration[$"PersonalData:DefaultProfileSources:{row.CreatedByUserId}"],
            AccountingCurrency currency => configuration[$"PersonalData:CurrencySources:{row.CreatedByUserId}:{currency.Code}"],
            _ => null
        };
        return string.IsNullOrEmpty(selected) || selected == database;
    }
    private async Task RequireDefaultSelectionsAsync(SqlSugarClient target)
    {
        var profiles = new List<(string Database,AccountingProfile Row)>();
        var currencies = new List<(string Database,AccountingCurrency Row)>();
        foreach (var org in await target.Queryable<Organization>().Where(x => x.IsReady).ToListAsync())
        {
            using var source = factory.Create(org.DatabaseName);
            profiles.AddRange((await ReadSourceRows<AccountingProfile>(source)).Select(x => (org.DatabaseName,x)));
            currencies.AddRange((await ReadSourceRows<AccountingCurrency>(source)).Select(x => (org.DatabaseName,x)));
        }
        var profileIds=profiles.Select(x=>x.Row.Id).ToHashSet();
        var currencyIds=currencies.Select(x=>x.Row.Id).ToHashSet();
        profiles.AddRange((await target.Queryable<AccountingProfile>().ToListAsync()).Where(x=>!profileIds.Contains(x.Id)).Select(x=> ("platform",x)));
        currencies.AddRange((await target.Queryable<AccountingCurrency>().ToListAsync()).Where(x=>!currencyIds.Contains(x.Id)).Select(x=> ("platform",x)));
        foreach (var group in profiles.GroupBy(x=>x.Row.CreatedByUserId))
        {
            var options=group.Select(x=>x.Database).Distinct().ToArray();
            var choice=configuration[$"PersonalData:DefaultProfileSources:{group.Key}"];
            if ((options.Length>1 || !string.IsNullOrEmpty(choice)) && !options.Contains(choice ?? ""))
                throw new BusinessException("默认配置来源需要人工选择：{0}，可选来源：{1}",HttpStatusCode.Conflict,group.Key?.ToString()??"",string.Join(",",options));
        }
        foreach (var group in currencies.GroupBy(x=>new{x.Row.CreatedByUserId,x.Row.Code}))
        {
            var options=group.Select(x=>x.Database).Distinct().ToArray();
            var choice=configuration[$"PersonalData:CurrencySources:{group.Key.CreatedByUserId}:{group.Key.Code}"];
            if ((options.Length>1 || !string.IsNullOrEmpty(choice)) && !options.Contains(choice ?? ""))
                throw new BusinessException("币种配置来源需要人工选择：{0}/{1}，可选来源：{2}",HttpStatusCode.Conflict,group.Key.CreatedByUserId?.ToString()??"",group.Key.Code,string.Join(",",options));
        }
    }
}
