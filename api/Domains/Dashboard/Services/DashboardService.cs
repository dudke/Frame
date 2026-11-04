// 页面路由 /
using API.Domains.Dashboard.Repositories;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
// 工作台统计 业务规则
using API.Tools.Common;
using API.Infrastructure;
using API.Domains.Dashboard.Entities;
namespace API.Domains.Dashboard.Services;
/// <summary>
/// 工作台指标与连续日期趋势
/// </summary>
/// <param name="repository">统计仓储</param>
/// <param name="options">趋势范围配置</param>
/// <param name="reads">组织业务读取缓存。</param>
/// <param name="organization">当前组织上下文。</param>
public sealed class DashboardService(DashboardRepository repository, FrameworkOptions options, ReadCache reads, API.Common.Services.OrganizationContext organization)
{
    /// <summary>
    /// 汇总真实接口次数 登录趋势 用户 角色和组织数量
    /// </summary>
    /// <returns>工作台数据</returns>
    public async Task<object> OverviewAsync()
        => await reads.GetAsync<object>($"dashboard:{organization.DatabaseName}:{organization.RequiredId}",
            new { options.DashboardDays, Day = DateTime.UtcNow.Date }, TimeSpan.FromSeconds(15), LoadOverviewAsync);

    /// <summary>缓存未命中时读取当前组织统计，实时监控接口不使用此缓存。</summary>
    private async Task<object> LoadOverviewAsync()
    {
        var start = DateTime.UtcNow.Date.AddDays(1 - options.DashboardDays);
        var rows = await repository.TrendAsync(start);
        var loginRows = await repository.LoginTrendAsync(start, start.AddDays(options.DashboardDays));
        var logins = loginRows.GroupBy(row => row.Day.Date).ToDictionary(group => group.Key, group => new { Successes = group.Sum(row => row.Successes), Failures = group.Sum(row => row.Failures) });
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
        var sessions = await repository.ClientSessionsAsync();
        var clients = new[] { ClientTypes.Web, ClientTypes.MiniProgram }.Select(clientType =>
        {
            var dailyTraffic = rows.ToDictionary(row => row.Day.Date, row => Traffic(row, clientType));
            var dailyLogins = loginRows.Where(row => row.ClientType == clientType).ToDictionary(row => row.Day.Date);
            var clientTrend = Enumerable.Range(0, options.DashboardDays).Select(offset =>
            {
                var day = start.AddDays(offset);
                var traffic = dailyTraffic.GetValueOrDefault(day);
                var login = dailyLogins.GetValueOrDefault(day);
                return new { date = day.ToString("yyyy-MM-dd"), requests = traffic.Requests, failures = traffic.Failures,
                    receivedBytes = traffic.ReceivedBytes, sentBytes = traffic.SentBytes, successes = login?.Successes ?? 0, loginFailures = login?.Failures ?? 0 };
            }).ToArray();
            return new { clientType, sessions = sessions.Where(row => row.ClientType == clientType).Sum(row => row.Sessions),
                requests = clientTrend.Sum(row => row.requests), failures = clientTrend.Sum(row => row.failures),
                receivedBytes = clientTrend.Sum(row => row.receivedBytes), sentBytes = clientTrend.Sum(row => row.sentBytes),
                successes = clientTrend.Sum(row => row.successes), loginFailures = clientTrend.Sum(row => row.loginFailures), trend = clientTrend };
        }).ToArray();
        var unclassifiedRequests = rows.Sum(row => Math.Max(0, row.Requests - row.WebRequests - row.MiniProgramRequests));
        var unclassifiedLogins = loginRows.Where(row => row.ClientType != ClientTypes.Web && row.ClientType != ClientTypes.MiniProgram)
            .Sum(row => row.Successes + row.Failures);
        var counts = await repository.CatalogCountsAsync();
        return new { users = counts.Users, roles = await repository.RolesAsync(),
            organizations = counts.Organizations, requests = trend.Sum(x => x.requests), trend, loginTrend, clients, unclassifiedRequests, unclassifiedLogins };
    }
    /// <summary>
    /// 读取单端日累计 历史总数不推测归属
    /// </summary>
    /// <param name="row">组织日统计</param>
    /// <param name="clientType">客户端类型</param>
    /// <returns>访问与正文流量</returns>
    private static (long Requests, long Failures, long ReceivedBytes, long SentBytes) Traffic(RequestDaily row, string clientType)
        => clientType == ClientTypes.MiniProgram
            ? (row.MiniProgramRequests, row.MiniProgramFailures, row.MiniProgramReceivedBytes, row.MiniProgramSentBytes)
            : (row.WebRequests, row.WebFailures, row.WebReceivedBytes, row.WebSentBytes);

}
