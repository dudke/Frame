// 页面路由 /dashboard
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Logs.Entities;

/// <summary>
/// 实时连接租约 跨实例共享并在异常退出后自动过期
/// </summary>
[SugarTable("auth_presence_connection", TableDescription = "实时连接租约")]
[SugarIndex("ux_presence_connection", nameof(ConnectionId), OrderByType.Asc, true)]
[SugarIndex("ix_presence_log", nameof(LogId), OrderByType.Asc)]
[SugarIndex("ix_presence_expiry", nameof(ExpiresAt), OrderByType.Asc)]
public sealed class PresenceConnection : BaseEntity
{
    /// <summary>
    /// SignalR 分配的连接标识
    /// </summary>
    [SugarColumn(ColumnDescription = "连接标识", Length = 128)]
    public string ConnectionId { get; set; } = "";
    /// <summary>
    /// 已验证的认证会话
    /// </summary>
    [SugarColumn(ColumnDescription = "会话标识")]
    public long SessionId { get; set; }
    /// <summary>
    /// 本次连续在线区间的记录
    /// </summary>
    [SugarColumn(ColumnDescription = "上线记录标识")]
    public long LogId { get; set; }
    /// <summary>
    /// 租约到期后不能继续计入在线人数
    /// </summary>
    [SugarColumn(ColumnDescription = "租约到期", ColumnDataType = "timestamp with time zone")]
    public DateTime ExpiresAt { get; set; }
}
