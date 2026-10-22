// 页面路由 /logs/audit-logs
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Logs.Entities;

/// <summary>
/// 业务审计元数据 避免采集密码 令牌与请求正文
/// </summary>
[SugarTable("log_audit")]
[SugarIndex("ix_audit_created", nameof(CreatedAt), OrderByType.Desc)]
public sealed class BusinessAuditLog : BaseEntity
{
    /// <summary>
    /// 业务模块
    /// </summary>
    [SugarColumn(ColumnDescription = "业务模块", Length = 100, DefaultValue = "''")] public string Module { get; set; } = "";
    /// <summary>
    /// 操作账号
    /// </summary>
    [SugarColumn(ColumnDescription = "操作账号", Length = 100, DefaultValue = "''")] public string UserName { get; set; } = "";
    /// <summary>
    /// 客户端地址
    /// </summary>
    [SugarColumn(ColumnDescription = "客户端地址", Length = 100, DefaultValue = "''")] public string ClientIp { get; set; } = "";
    /// <summary>
    /// 操作
    /// </summary>
    [SugarColumn(ColumnDescription = "操作", Length = 100)] public string Action { get; set; } = "";
    /// <summary>
    /// 业务对象
    /// </summary>
    [SugarColumn(ColumnDescription = "业务对象", Length = 200)] public string Target { get; set; } = "";
    /// <summary>
    /// 链路标识
    /// </summary>
    [SugarColumn(ColumnDescription = "链路标识", Length = 200)] public string TraceId { get; set; } = "";
}
