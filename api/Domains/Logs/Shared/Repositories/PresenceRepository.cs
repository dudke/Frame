// 页面路由 /dashboard
using API.Authentication.Entities;
using API.Authentication.Services;
using API.Domains.Logs.Entities;
using API.Domains.SystemManagement.Entities;
using API.Domains.Platform.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;

namespace API.Domains.Logs.Repositories;

/// <summary>
/// 主库连接租约与上线区间 使用会话级事务锁协调多标签和多实例
/// </summary>
/// <param name="factory">主库连接工厂</param>
public sealed class PresenceRepository(DatabaseFactory factory)
{
    /// <summary>
    /// 心跳续约后允许的最长无响应秒数
    /// </summary>
    public const int LeaseSeconds = 45;
    /// <summary>
    /// 正常断开后的重连宽限秒数
    /// </summary>
    public const int ReconnectSeconds = 10;

    /// <summary>
    /// 建立连接并复用同会话的连续在线区间
    /// </summary>
    /// <param name="connectionId">服务器连接标识</param>
    /// <param name="sessionId">认证会话</param>
    /// <param name="userId">认证用户</param>
    /// <param name="organizationId">认证组织</param>
    /// <param name="clientIp">可信客户端地址</param>
    /// <param name="userAgent">浏览器信息</param>
    /// <returns>连接建立任务</returns>
    public async Task ConnectAsync(string connectionId, long sessionId, long userId, long organizationId, string clientIp, string userAgent)
    {
        using var db = factory.Create(factory.CatalogName);
        await db.Ado.BeginTranAsync();
        try
        {
            await LockAsync(db, sessionId);
            var now = DateTime.UtcNow;
            var session = await ValidSessions(db, now).Where(x => x.Id == sessionId
                && x.UserId == userId && x.OrganizationId == organizationId).FirstAsync();
            if (session is null) throw new InvalidOperationException("认证会话已失效");
            await CloseAsync(db, sessionId, now, false);
            var log = await db.Queryable<LoginLog>().Where(x => x.SessionId == sessionId && x.RecordType == LoginLog.Online && !x.IsDeleted).FirstAsync();
            if (log is null)
            {
                var login = await db.Queryable<LoginLog>().Where(x => x.SessionId == sessionId && x.RecordType == LoginLog.Login).FirstAsync();
                var name = login?.UserName ?? (await db.Queryable<User>().Where(x => x.Id == userId).FirstAsync())?.UserName ?? "";
                log = new LoginLog { ClientType = session.ClientType, LoginMethod = login?.LoginMethod ?? "密码登录", SessionId = sessionId, UserId = userId, UserName = name, OrganizationId = organizationId,
                    CreatedByUserId = userId, RecordType = LoginLog.Online, IsSuccess = true, Reason = "实时连接已建立",
                    ConnectedAt = now, LastSeenAt = now, OnlineSeconds = 0, ClientIp = clientIp, UserAgent = userAgent };
                await db.Insertable(log).ExecuteCommandAsync();
            }
            await db.Insertable(new PresenceConnection { ConnectionId = connectionId, SessionId = sessionId, LogId = log.Id,
                OrganizationId = organizationId, CreatedByUserId = userId, ExpiresAt = now.AddSeconds(LeaseSeconds) }).ExecuteCommandAsync();
            await db.Ado.CommitTranAsync();
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }

    /// <summary>
    /// 续期真实连接 已撤销会话不能维持在线
    /// </summary>
    /// <param name="connectionId">服务器连接标识</param>
    /// <param name="sessionId">认证会话</param>
    /// <returns>会话及租约是否有效</returns>
    public async Task<bool> HeartbeatAsync(string connectionId, long sessionId)
    {
        using var db = factory.Create(factory.CatalogName);
        await db.Ado.BeginTranAsync();
        try
        {
            await LockAsync(db, sessionId);
            var now = DateTime.UtcNow;
            var valid = await ValidSessions(db, now).Where(x => x.Id == sessionId).AnyAsync();
            var lease = await db.Queryable<PresenceConnection>().InnerJoin<LoginLog>((p, l) => p.LogId == l.Id)
                .Where((p, l) => p.ConnectionId == connectionId && p.SessionId == sessionId && p.ExpiresAt > now && l.RecordType == LoginLog.Online)
                .Select((p, l) => new { p.Id, p.LogId, l.ConnectedAt }).FirstAsync();
            if (valid && lease is not null)
            {
                await db.Updateable<PresenceConnection>().SetColumns(x => new PresenceConnection { ExpiresAt = now.AddSeconds(LeaseSeconds) })
                    .Where(x => x.Id == lease.Id).ExecuteCommandAsync();
                var seconds = Math.Max(0L, (long)(now - UtcTime.FromDatabase(lease.ConnectedAt ?? now)).TotalSeconds);
                await db.Updateable<LoginLog>().SetColumns(x => new LoginLog { LastSeenAt = now, OnlineSeconds = seconds })
                    .Where(x => x.Id == lease.LogId && x.RecordType == LoginLog.Online).ExecuteCommandAsync();
            }
            await db.Ado.CommitTranAsync();
            return valid && lease is not null;
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }

    /// <summary>
    /// 已关闭连接保留短暂重连宽限 其他标签页不受影响
    /// </summary>
    /// <param name="connectionId">服务器连接标识</param>
    /// <returns>更新任务</returns>
    public async Task DisconnectAsync(string connectionId)
    {
        using var db = factory.Create(factory.CatalogName);
        var end = DateTime.UtcNow.AddSeconds(ReconnectSeconds);
        await db.Updateable<PresenceConnection>().SetColumns(x => new PresenceConnection { ExpiresAt = end })
            .Where(x => x.ConnectionId == connectionId && x.ExpiresAt > end).ExecuteCommandAsync();
    }

    /// <summary>
    /// 为已有断开区间补齐时长 不修改已有结算值
    /// </summary>
    /// <returns>历史时长补齐任务</returns>
    public async Task BackfillDurationsAsync()
    {
        using var db = factory.Create(factory.CatalogName);
        while (true)
        {
            var rows = await db.Queryable<LoginLog>().Where(x => x.RecordType == LoginLog.Disconnected && !x.IsDeleted
                && x.OnlineSeconds == null && x.ConnectedAt != null && x.DisconnectedAt != null).Take(1000)
                .Select(x => new LoginLog { Id = x.Id, ConnectedAt = x.ConnectedAt, LastSeenAt = x.LastSeenAt, DisconnectedAt = x.DisconnectedAt }).ToListAsync();
            if (rows.Count == 0) break;
            foreach (var row in rows) row.OnlineSeconds = Duration(row, row.DisconnectedAt!.Value);
            await db.Updateable(rows).UpdateColumns(x => x.OnlineSeconds).ExecuteCommandAsync();
        }
    }

    /// <summary>
    /// 关闭无有效连接或认证失效的区间 并清除过期租约
    /// </summary>
    /// <returns>清理任务</returns>
    public async Task ReconcileAsync()
    {
        using var db = factory.Create(factory.CatalogName);
        var now = DateTime.UtcNow;
        var sessions = await db.Queryable<LoginLog>().LeftJoin<AuthSession>((l, s) => l.SessionId == s.Id)
            .LeftJoin<User>((l, s, u) => s.UserId == u.Id).LeftJoin<Organization>((l, s, u, o) => s.OrganizationId == o.Id)
            .Where((l, s, u, o) => !l.IsDeleted && l.RecordType == LoginLog.Online && l.SessionId != null
                && (SqlFunc.IsNull(s.Id, 0L) == 0 || s.IsDeleted || s.ExpiresAt <= now
                    || SqlFunc.IsNull(u.Id, 0L) == 0 || u.IsDeleted || !u.Enabled
                    || SqlFunc.IsNull(o.Id, 0L) == 0 || o.IsDeleted || !o.Enabled || !o.IsReady
                    || !SqlFunc.Subqueryable<PresenceConnection>().Where(p => p.LogId == l.Id && p.ExpiresAt > now).Any()))
            .Select((l, s, u, o) => l.SessionId!.Value).Distinct().Take(500).ToListAsync();
        foreach (var sessionId in sessions)
        {
            await db.Ado.BeginTranAsync();
            try
            {
                await LockAsync(db, sessionId);
                now = DateTime.UtcNow;
                var valid = await ValidSessions(db, now).Where(x => x.Id == sessionId).AnyAsync();
                await CloseAsync(db, sessionId, now, !valid);
                await db.Ado.CommitTranAsync();
            }
            catch { await db.Ado.RollbackTranAsync(); throw; }
        }
        await db.Deleteable<PresenceConnection>().Where(x => x.ExpiresAt <= now).ExecuteCommandAsync();
    }

    /// <summary>
    /// 查询组织与角色数据范围内的在线区间
    /// </summary>
    /// <param name="organizationId">已授权目标组织</param>
    /// <param name="start">趋势起始时间</param>
    /// <param name="permissions">角色数据权限</param>
    /// <returns>可见上线区间</returns>
    public async Task<List<LoginLog>> SpansAsync(long organizationId, DateTime start, DataPermissionService permissions)
    {
        using var db = factory.Create(factory.CatalogName);
        // 当前驱动组合无法正确翻译取反 HasValue 与或条件 使用显式空值比较保留 OR
        var query = db.Queryable<LoginLog>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId
            && x.RecordType != LoginLog.Login && x.ConnectedAt != null
            && (x.DisconnectedAt == null || x.DisconnectedAt >= start));
        var rows = await (await permissions.ApplyAsync(query)).Select(x => new LoginLog
        {
            Id = x.Id, UserId = x.UserId, SessionId = x.SessionId, UserName = x.UserName, RecordType = x.RecordType, ClientType = x.ClientType,
            ConnectedAt = x.ConnectedAt, LastSeenAt = x.LastSeenAt, DisconnectedAt = x.DisconnectedAt,
            OnlineSeconds = x.OnlineSeconds
        }).ToListAsync();
        // 仅用相同组织的真实认证会话补齐缺失类型 不按浏览器信息猜测历史归属
        var missing = rows.Where(x => string.IsNullOrWhiteSpace(x.ClientType) && x.SessionId != null).Select(x => x.SessionId!.Value).Distinct().ToArray();
        if (missing.Length > 0)
        {
            var sessions = await db.Queryable<AuthSession>().Where(x => missing.Contains(x.Id) && x.OrganizationId == organizationId)
                .Select(x => new AuthSession { Id = x.Id, ClientType = x.ClientType }).ToListAsync();
            var types = sessions.ToDictionary(x => x.Id, x => x.ClientType);
            foreach (var row in rows.Where(x => string.IsNullOrWhiteSpace(x.ClientType) && x.SessionId != null))
                row.ClientType = types.GetValueOrDefault(row.SessionId!.Value) ?? "";
        }
        return rows;
    }

    /// <summary>
    /// 获取仍有租约且认证有效的在线区间标识
    /// </summary>
    /// <param name="organizationId">目标组织</param>
    /// <returns>有效上线记录标识</returns>
    public async Task<List<long>> ActiveLogIdsAsync(long organizationId)
    {
        using var db = factory.Create(factory.CatalogName);
        var now = DateTime.UtcNow;
        return await db.Queryable<PresenceConnection>().InnerJoin<AuthSession>((p, s) => p.SessionId == s.Id)
            .InnerJoin<User>((p, s, u) => s.UserId == u.Id).InnerJoin<Organization>((p, s, u, o) => s.OrganizationId == o.Id)
            .Where((p, s, u, o) => p.OrganizationId == organizationId && p.ExpiresAt > now && !s.IsDeleted && s.ExpiresAt > now
                && !u.IsDeleted && u.Enabled && !o.IsDeleted && o.Enabled && o.IsReady)
            .Select((p, s, u, o) => p.LogId).Distinct().ToListAsync();
    }

    /// <summary>
    /// 读取本人在登录组织中仍有真实连接的小程序登录时间
    /// </summary>
    /// <param name="organizationId">登录组织</param>
    /// <param name="userId">认证账号</param>
    /// <returns>最近在线小程序的登录时间 无在线连接时为空</returns>
    public async Task<DateTime?> MiniProgramLoginAsync(long organizationId, long userId)
    {
        using var db = factory.Create(factory.CatalogName);
        var now = DateTime.UtcNow;
        var row = await ValidSessions(db, now).Where(s => s.OrganizationId == organizationId && s.UserId == userId && s.ClientType == "mini-program"
            && SqlFunc.Subqueryable<PresenceConnection>().Where(p => p.SessionId == s.Id && p.ExpiresAt > now).Any())
            .OrderByDescending(s => s.CreatedAt).FirstAsync();
        return row is null ? null : UtcTime.FromDatabase(row.CreatedAt);
    }

    /// <summary>
    /// 读取本人仍有效的网页会话用于推送小程序状态
    /// </summary>
    /// <param name="organizationId">登录组织</param>
    /// <param name="userId">认证账号</param>
    /// <returns>有效网页会话标识</returns>
    public async Task<long[]> WebSessionIdsAsync(long organizationId, long userId)
    {
        using var db = factory.Create(factory.CatalogName);
        return (await ValidSessions(db, DateTime.UtcNow).Where(s => s.OrganizationId == organizationId && s.UserId == userId && s.ClientType == "web")
            .Select(s => s.Id).ToListAsync()).ToArray();
    }

    /// <summary>
    /// 同会话的连接创建 续期和关闭共用事务锁
    /// </summary>
    /// <param name="db">事务连接</param>
    /// <param name="sessionId">认证会话</param>
    /// <returns>等待锁任务</returns>
    private static Task LockAsync(SqlSugarClient db, long sessionId)
        => db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(@sessionId)", new { sessionId });

    /// <summary>
    /// 账号 组织和会话均有效时才允许延续在线租约
    /// </summary>
    /// <param name="db">主库连接</param>
    /// <param name="now">当前时间</param>
    /// <returns>有效认证会话查询</returns>
    private static ISugarQueryable<AuthSession> ValidSessions(SqlSugarClient db, DateTime now)
        => db.Queryable<AuthSession>().Where(x => !x.IsDeleted && x.ExpiresAt > now
            && SqlFunc.Subqueryable<User>().Where(u => u.Id == x.UserId && !u.IsDeleted && u.Enabled).Any()
            && SqlFunc.Subqueryable<Organization>().Where(o => o.Id == x.OrganizationId && !o.IsDeleted && o.Enabled && o.IsReady).Any());

    /// <summary>
    /// 仅关闭最后一条租约已失效的在线区间
    /// </summary>
    /// <param name="db">持有会话锁的连接</param>
    /// <param name="sessionId">认证会话</param>
    /// <param name="now">判定时间</param>
    /// <param name="revoked">认证是否失效</param>
    /// <returns>关闭任务</returns>
    private static async Task CloseAsync(SqlSugarClient db, long sessionId, DateTime now, bool revoked)
    {
        var rows = await db.Queryable<LoginLog>().Where(l => l.SessionId == sessionId && !l.IsDeleted && l.RecordType == LoginLog.Online
                && (revoked || !SqlFunc.Subqueryable<PresenceConnection>().Where(p => p.LogId == l.Id && p.ExpiresAt > now).Any()))
            .Select(l => new LoginLog { Id = l.Id, ConnectedAt = l.ConnectedAt, LastSeenAt = l.LastSeenAt }).ToListAsync();
        if (rows.Count == 0) return;
        foreach (var row in rows)
        {
            row.RecordType = LoginLog.Disconnected;
            row.DisconnectedAt = now;
            row.OnlineSeconds = Duration(row, now);
            row.Reason = revoked ? "登录会话已结束" : "连接关闭或心跳超时";
            row.UpdatedAt = now;
        }
        await db.Updateable(rows).UpdateColumns(x => new { x.RecordType, x.DisconnectedAt, x.OnlineSeconds, x.Reason, x.UpdatedAt }).ExecuteCommandAsync();
    }

    /// <summary>
    /// 以最后心跳加租约上限结算时长 避免断线检测延迟扩大在线时间
    /// </summary>
    /// <param name="row">在线区间</param>
    /// <param name="end">本次确认结束时间</param>
    /// <returns>非负秒数</returns>
    private static long Duration(LoginLog row, DateTime end)
    {
        end = UtcTime.FromDatabase(end);
        var start = UtcTime.FromDatabase(row.ConnectedAt ?? end);
        var limit = UtcTime.FromDatabase(row.LastSeenAt ?? start).AddSeconds(LeaseSeconds);
        return Math.Max(0L, (long)((end < limit ? end : limit) - start).TotalSeconds);
    }
}
