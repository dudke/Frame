// 工作台统计 业务规则
using API.Entities;
using API.Repositories;
using API.Tools.Common;
namespace API.Services;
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
        var loginTrend = Enumerable.Range(0, options.DashboardDays).Select(offset =>
        {
            var day = start.AddDays(offset);
            var daily = loginRows.FirstOrDefault(x => x.Day.Date == day);
            return new { date = day.ToString("MM-dd"), successes = daily?.Successes ?? 0, failures = daily?.Failures ?? 0 };
        }).ToArray();
        var trend = Enumerable.Range(0, options.DashboardDays).Select(offset =>
        {
            var day = start.AddDays(offset);
            var daily = rows.Where(x => x.Day.Date == day).ToArray();
            return new { date = day.ToString("MM-dd"), requests = daily.Sum(x => x.Requests), failures = daily.Sum(x => x.Failures) };
        }).ToArray();
        return new { users = await repository.CountAsync<User>(), roles = await repository.CountAsync<Role>(),
            organizations = await repository.CountAsync<Organization>(), requests = trend.Sum(x => x.requests), trend, loginTrend };
    }
}
