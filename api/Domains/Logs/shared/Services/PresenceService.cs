// 页面路由 /dashboard
using API.Authentication.Services;
using API.Common.Services;
using API.Domains.Logs.Entities;
using API.Domains.Logs.Repositories;
using API.Tools.Common;

namespace API.Domains.Logs.Services;

/// <summary>
/// 按授权范围汇总在线登录会话和最近二十四小时在线趋势
/// </summary>
/// <param name="repository">上线记录仓储</param>
/// <param name="permissions">角色数据范围</param>
/// <param name="organization">已授权组织</param>
public sealed class PresenceService(PresenceRepository repository, DataPermissionService permissions, OrganizationContext organization)
{
    /// <summary>
    /// 读取当前在线人数 历史点只统计真实记录覆盖的在线区间
    /// </summary>
    /// <returns>快照与在线会话标识</returns>
    public async Task<object> SnapshotAsync()
    {
        var now = DateTime.UtcNow;
        var start = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Utc).AddHours(-24);
        var spans = await repository.SpansAsync(organization.RequiredId, start, permissions);
        var activeIds = (await repository.ActiveLogIdsAsync(organization.RequiredId)).ToHashSet();
        var active = spans.Where(x => x.RecordType == LoginLog.Online && activeIds.Contains(x.Id)).ToArray();
        return Summary(spans.ToArray(), active, start, now);
    }

    /// <summary>
    /// 在相同授权区间内按客户端统计在线人数并保持登录会话计数口径
    /// </summary>
    /// <param name="spans">已授权上线区间</param>
    /// <param name="active">当前有效上线区间</param>
    /// <param name="start">小时采样起点</param>
    /// <param name="now">本次采样时间</param>
    /// <param name="clientType">客户端分类 空值表示全部客户端</param>
    /// <returns>在线快照与分端采样</returns>
    private static object Summary(LoginLog[] spans, LoginLog[] active, DateTime start, DateTime now, string clientType = "")
    {
        // 每个在线区间只计算一次边界 同一会话的多个区间使用引用计数避免重复人数
        var boundaries = spans.SelectMany(x => new[] {
            (At: Utc(x.ConnectedAt!.Value), Session: SessionKey(x), Delta: 1),
            (At: EffectiveEnd(x), Session: SessionKey(x), Delta: -1) }).OrderBy(x => x.At).ToArray();
        var cursor = 0;
        var coveringSessions = new Dictionary<string, int>();
        var earliest = spans.Length == 0 ? DateTime.MaxValue : spans.Min(x => Utc(x.ConnectedAt!.Value));
        var trend = Enumerable.Range(0, 25).Select(index =>
        {
            var at = start.AddHours(index);
            while (cursor < boundaries.Length && boundaries[cursor].At <= at)
            {
                var edge = boundaries[cursor++];
                var count = coveringSessions.GetValueOrDefault(edge.Session) + edge.Delta;
                if (count == 0) coveringSessions.Remove(edge.Session); else coveringSessions[edge.Session] = count;
            }
            var sessionIds = index == 24 ? active.Select(SessionKey).Distinct().ToArray()
                : coveringSessions.Where(x => x.Value > 0).Select(x => x.Key.ToString()).ToArray();
            var observed = earliest <= at || index == 24;
            return new { at = index == 24 ? now : at, count = observed ? (int?)sessionIds.Length : null, sessionIds };
        }).ToArray();
        return new { clientType, clients = clientType.Length == 0
                ? new[] { "web", "mini-program" }.Select(type => Summary(spans.Where(x => x.ClientType == type).ToArray(), active.Where(x => x.ClientType == type).ToArray(), start, now, type)).ToArray()
                : Array.Empty<object>(), sampledAt = now, leaseSeconds = PresenceRepository.LeaseSeconds, reconnectSeconds = PresenceRepository.ReconnectSeconds,
            count = active.Select(SessionKey).Distinct().Count(), sessions = active.Select(SessionKey).Distinct().Count(),
            trend, sessionIds = active.Select(SessionKey).Distinct().ToArray(), userIds = active.Where(x => x.UserId.HasValue).Select(x => x.UserId!.Value.ToString()).Distinct().ToArray(),
            longestOnlineSeconds = active.Length == 0 ? 0L : active.Max(x => Math.Max(0L, (long)(now - Utc(x.ConnectedAt!.Value)).TotalSeconds)) };
    }

    /// <summary>
    /// 使用登录会话标识合并连续区间 历史缺失会话时保留独立记录
    /// </summary>
    /// <param name="row">上线区间</param>
    /// <returns>字符串会话标识</returns>
    private static string SessionKey(LoginLog row) => row.SessionId?.ToString() ?? $"log:{row.Id}";

    /// <summary>
    /// 数据库存储统一按协调世界时输出
    /// </summary>
    /// <param name="value">数据库时间</param>
    /// <returns>带 UTC 标记的时间</returns>
    private static DateTime Utc(DateTime value) => UtcTime.FromDatabase(value);

    /// <summary>
    /// 服务停机后的历史区间最多延续到最后租约到期 避免把停机时间算作在线
    /// </summary>
    /// <param name="row">连续在线区间</param>
    /// <returns>有效区间结束时间</returns>
    private static DateTime EffectiveEnd(LoginLog row)
    {
        var leaseEnd = Utc(row.LastSeenAt ?? row.ConnectedAt!.Value).AddSeconds(PresenceRepository.LeaseSeconds);
        return row.DisconnectedAt is { } end && Utc(end) < leaseEnd ? Utc(end) : leaseEnd;
    }
}
