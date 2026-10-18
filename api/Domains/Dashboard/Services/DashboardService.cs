using API.Domains.Dashboard.Repositories;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
// 工作台统计 业务规则
using API.Tools.Common;
namespace API.Domains.Dashboard.Services;
/// <summary>
/// 工作台指标与连续日期趋势
/// </summary>
/// <param name="repository">统计仓储</param>
/// <param name="options">趋势范围配置</param>
public sealed class DashboardService(DashboardRepository repository, FrameworkOptions options)
{
    /// <summary>
    /// 汇总真实接口次数 登录趋势 用户 角色和组织数量
    /// </summary>
    /// <returns>工作台数据</returns>
    public async Task<object> OverviewAsync()
    {
        var start = DateTime.UtcNow.Date.AddDays(1 - options.DashboardDays);
        var rows = await repository.TrendAsync(start);
        var loginRows = await repository.LoginTrendAsync(start, start.AddDays(options.DashboardDays));
        var logins = loginRows.ToDictionary(x => x.Day.Date);
        var requests = rows.GroupBy(x => x.Day.Date).ToDictionary(x => x.Key, x => new { requests = x.Sum(r => r.Requests), failures = x.Sum(r => r.Failures) });
        var loginTrend = Enumerable.Range(0, options.DashboardDays).Select(offset =>
        {
            var day = start.AddDays(offset);
            var daily = logins.GetValueOrDefault(day);
            return new { date = day.ToString("MM-dd"), successes = daily?.Successes ?? 0, failures = daily?.Failures ?? 0 };
        }).ToArray();
        var trend = Enumerable.Range(0, options.DashboardDays).Select(offset =>
        {
            var day = start.AddDays(offset);
            var daily = requests.GetValueOrDefault(day);
            return new { date = day.ToString("MM-dd"), requests = daily?.requests ?? 0, failures = daily?.failures ?? 0 };
        }).ToArray();
        var counts = await repository.CatalogCountsAsync();
        return new { users = counts.Users, roles = await repository.RolesAsync(),
            organizations = counts.Organizations, requests = trend.Sum(x => x.requests), trend, loginTrend };
    }
}
