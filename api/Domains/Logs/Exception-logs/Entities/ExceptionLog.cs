// 页面路由 /logs/exception-logs
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Logs.Entities;

/// <summary>
/// 主库异常索引 详细堆栈留在受保护的 Serilog 文件中
/// </summary>
[SugarTable("log_exception")]
[SugarIndex("ix_exception_org_ack", nameof(OrganizationId), OrderByType.Asc, nameof(AcknowledgedAt), OrderByType.Asc)]
[SugarIndex("ix_exception_created", nameof(CreatedAt), OrderByType.Desc)]
public sealed class ExceptionLog : BaseEntity
{
    /// <summary>
    /// 接口处理耗时毫秒 历史未采集数据为空
    /// </summary>
    [SugarColumn(ColumnDescription = "接口耗时", IsNullable = true)] public long? ElapsedMilliseconds { get; set; }

    /// <summary>
    /// 告警确认时间 未确认时为空
    /// </summary>
    [SugarColumn(ColumnDescription = "告警确认时间", ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? AcknowledgedAt { get; set; }
    /// <summary>
    /// 确认告警的账号
    /// </summary>
    [SugarColumn(ColumnDescription = "告警确认人", IsNullable = true)] public long? AcknowledgedByUserId { get; set; }
    /// <summary>
    /// 操作账号
    /// </summary>
    [SugarColumn(ColumnDescription = "操作账号", Length = 100, DefaultValue = "''")] public string UserName { get; set; } = "";
    /// <summary>
    /// 客户端地址
    /// </summary>
    [SugarColumn(ColumnDescription = "客户端地址", Length = 100, DefaultValue = "''")] public string ClientIp { get; set; } = "";
    /// <summary>
    /// 请求方法
    /// </summary>
    [SugarColumn(ColumnDescription = "请求方法", Length = 10, DefaultValue = "''")] public string HttpMethod { get; set; } = "";
    /// <summary>
    /// 异常说明
    /// </summary>
    [SugarColumn(ColumnDescription = "异常说明", Length = 300, DefaultValue = "'服务器处理异常，请根据链路标识查询服务器日志'")] public string Summary { get; set; } = "服务器处理异常，请根据链路标识查询服务器日志";
    /// <summary>
    /// 链路标识
    /// </summary>
    [SugarColumn(ColumnDescription = "链路标识", Length = 200)] public string TraceId { get; set; } = "";
    /// <summary>
    /// 请求路径
    /// </summary>
    [SugarColumn(ColumnDescription = "请求路径", ColumnDataType = "text")] public string Path { get; set; } = "";
    /// <summary>
    /// 异常类型
    /// </summary>
    [SugarColumn(ColumnDescription = "异常类型", Length = 300)] public string ExceptionType { get; set; } = "";
    /// <summary>
    /// 状态码
    /// </summary>
    [SugarColumn(ColumnDescription = "状态码")]
    public int StatusCode { get; set; }
}
