using API.Authentication.Services;
using API.Common.Services;
using API.Domains.Logs.Entities;
using API.Domains.Logs.Repositories;
using API.Tools.Common;

namespace API.Domains.Logs.Services;

/// <summary>
/// 按授权范围汇总去重在线账号和最近半小时在线趋势
/// </summary>
/// <param name="repository">上线记录仓储</param>
/// <param name="permissions">角色数据范围</param>
/// <param name="organization">已授权组织</param>
public sealed class PresenceService(PresenceRepository repository, DataPermissionService permissions, OrganizationContext organization)
{
    /// <summary>
    /// 读取当前在线人数 历史点只统计真实记录覆盖的在线区间
    /// </summary>
    /// <returns>快照与去重用户标识</returns>
    public async Task<object> SnapshotAsync()
    {
        var now = DateTime.UtcNow;
        var start = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc).AddMinutes(-30);
        var spans = await repository.SpansAsync(organization.RequiredId, start, permissions);
        var activeIds = (await repository.ActiveLogIdsAsync(organization.RequiredId)).ToHashSet();
        var active = spans.Where(x => x.RecordType == LoginLog.Online && activeIds.Contains(x.Id)).ToArray();
        // 每个在线区间只计算一次边界 同账号多会话使用引用计数避免重复人数
        var boundaries = spans.Where(x => x.UserId.HasValue).SelectMany(x => new[] {
            (At: Utc(x.ConnectedAt!.Value), User: x.UserId!.Value, Delta: 1),
            (At: EffectiveEnd(x), User: x.UserId!.Value, Delta: -1) }).OrderBy(x => x.At).ToArray();
        var cursor = 0;
        var coveringUsers = new Dictionary<long, int>();
        var earliest = spans.Count == 0 ? DateTime.MaxValue : spans.Min(x => Utc(x.ConnectedAt!.Value));
        var trend = Enumerable.Range(0, 31).Select(index =>
        {
            var at = index == 30 ? now : start.AddMinutes(index);
            while (cursor < boundaries.Length && boundaries[cursor].At <= at)
            {
                var edge = boundaries[cursor++];
                var count = coveringUsers.GetValueOrDefault(edge.User) + edge.Delta;
                if (count == 0) coveringUsers.Remove(edge.User); else coveringUsers[edge.User] = count;
            }
            var users = index == 30 ? active.Where(x => x.UserId.HasValue).Select(x => x.UserId!.Value.ToString()).Distinct().ToArray()
                : coveringUsers.Where(x => x.Value > 0).Select(x => x.Key.ToString()).ToArray();
            var observed = earliest <= at || index == 30;
            return new { at, count = observed ? (int?)users.Length : null, userIds = users };
        }).ToArray();
        return new { sampledAt = now, leaseSeconds = PresenceRepository.LeaseSeconds, reconnectSeconds = PresenceRepository.ReconnectSeconds,
            count = active.Where(x => x.UserId.HasValue).Select(x => x.UserId).Distinct().Count(), sessions = active.Length,
            trend, online = active.OrderByDescending(x => x.ConnectedAt).Select(x => new { userId = x.UserId?.ToString(), x.UserName,
                connectedAt = Utc(x.ConnectedAt!.Value), lastSeenAt = x.LastSeenAt is { } seen ? (DateTime?)Utc(seen) : null,
                onlineSeconds = Math.Max(0L, (long)(now - Utc(x.ConnectedAt!.Value)).TotalSeconds) }).ToArray() };
    }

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
