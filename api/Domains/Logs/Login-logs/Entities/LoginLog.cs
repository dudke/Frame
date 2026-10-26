// 页面路由 /logs/login-logs
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Logs.Entities;

/// <summary>
/// 上线记录 保留登录事件和每次连续在线区间
/// </summary>
[SugarTable("log_login_log", TableDescription = "上线记录")]
[SugarIndex("ix_login_presence_session", nameof(SessionId), OrderByType.Asc, nameof(RecordType), OrderByType.Asc)]
[SugarIndex("ix_login_org_created", nameof(OrganizationId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
[SugarIndex("ix_login_org_presence", nameof(OrganizationId), OrderByType.Asc, nameof(DisconnectedAt), OrderByType.Desc)]
public sealed class LoginLog : BaseEntity
{
    /// <summary>
    /// 客户端类型 历史未记录的日志保持空值
    /// </summary>
    [SugarColumn(ColumnDescription = "客户端类型", Length = 30, DefaultValue = "''")]
    public string ClientType { get; set; } = "";
    /// <summary>
    /// 一次登录尝试的结果
    /// </summary>
    public const string Login = "登录";
    /// <summary>
    /// 仍处于有效连接期的在线区间
    /// </summary>
    public const string Online = "当前在线";
    /// <summary>
    /// 连接结束且时长已固化的区间
    /// </summary>
    public const string Disconnected = "断开连接";
    /// <summary>
    /// 上线记录类型 历史登录记录默认为登录
    /// </summary>
    [SugarColumn(ColumnDescription = "记录状态", Length = 30, DefaultValue = "'登录'")]
    public string RecordType { get; set; } = Login;
    /// <summary>
    /// 认证会话 不以客户端提交值建立关联
    /// </summary>
    [SugarColumn(ColumnDescription = "会话标识", IsNullable = true)]
    public long? SessionId { get; set; }
    /// <summary>
    /// 服务器确认建立实时连接的时间
    /// </summary>
    [SugarColumn(ColumnDescription = "上线时间", ColumnDataType = "timestamp with time zone", IsNullable = true)]
    public DateTime? ConnectedAt { get; set; }
    /// <summary>
    /// 服务器最后收到业务心跳的时间
    /// </summary>
    [SugarColumn(ColumnDescription = "最后心跳", ColumnDataType = "timestamp with time zone", IsNullable = true)]
    public DateTime? LastSeenAt { get; set; }
    /// <summary>
    /// 服务器确认断开的时间 不等同于最后心跳时间
    /// </summary>
    [SugarColumn(ColumnDescription = "确认断开时间", ColumnDataType = "timestamp with time zone", IsNullable = true)]
    public DateTime? DisconnectedAt { get; set; }
    /// <summary>
    /// 连续在线区间累计秒数 心跳更新并在断开时持久结算
    /// </summary>
    [SugarColumn(ColumnDescription = "在线时长秒", IsNullable = true)]
    public long? OnlineSeconds { get; set; }
    /// <summary>
    /// 登录浏览器与设备信息
    /// </summary>
    [SugarColumn(ColumnDescription = "浏览器与设备", Length = 1000, DefaultValue = "''")]
    public string UserAgent { get; set; } = "";
    /// <summary>
    /// 登录使用的认证方式
    /// </summary>
    [SugarColumn(ColumnDescription = "登录方式", Length = 40, DefaultValue = "'密码登录'")]
    public string LoginMethod { get; set; } = "密码登录";
    /// <summary>
    /// 登录请求链路标识
    /// </summary>
    [SugarColumn(ColumnDescription = "请求链路", Length = 200, DefaultValue = "''")]
    public string TraceId { get; set; } = "";
    /// <summary>
    /// 用户标识
    /// </summary>
    [SugarColumn(ColumnDescription = "用户标识", IsNullable = true)]
    public long? UserId { get; set; }
    /// <summary>
    /// 登录账号
    /// </summary>
    [SugarColumn(ColumnDescription = "登录账号", Length = 100)]
    public string UserName { get; set; } = "";
    /// <summary>
    /// 客户端地址
    /// </summary>
    [SugarColumn(ColumnDescription = "客户端地址", Length = 100)]
    public string ClientIp { get; set; } = "";
    /// <summary>
    /// 成功标记
    /// </summary>
    [SugarColumn(ColumnDescription = "成功标记")]
    public bool IsSuccess { get; set; }
    /// <summary>
    /// 结果说明
    /// </summary>
    [SugarColumn(ColumnDescription = "结果说明", Length = 200)]
    public string Reason { get; set; } = "";
}
