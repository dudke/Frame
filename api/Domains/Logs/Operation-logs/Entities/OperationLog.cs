// 页面路由 /logs/operation-logs
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Logs.Entities;

/// <summary>
/// 后台业务操作日志 记录写入操作的执行者 目标及结果
/// </summary>
[SugarTable("log_operation_log", TableDescription = "操作日志")]
[SugarIndex("ix_operation_org_created", nameof(OrganizationId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
[SugarIndex("ix_log_operation_log_created_at", nameof(CreatedAt), OrderByType.Desc)]
public sealed class OperationLog : BaseEntity
{
    /// <summary>
    /// 请求所属客户端类型
    /// </summary>
    [SugarColumn(ColumnDescription = "客户端类型", Length = 30, DefaultValue = "''")]
    public string ClientType { get; set; } = "";
    /// <summary>
    /// 应用实际读取的请求正文流量 单位字节
    /// </summary>
    [SugarColumn(ColumnDescription = "请求正文流量字节", DefaultValue = "0")]
    public long ReceivedBytes { get; set; }
    /// <summary>
    /// 应用实际写出的响应正文流量 单位字节 不含压缩与传输协议开销
    /// </summary>
    [SugarColumn(ColumnDescription = "响应正文流量字节", DefaultValue = "0")]
    public long SentBytes { get; set; }
    #region 操作信息
    /// <summary>
    /// 业务模块 对应控制器名称
    /// </summary>
    [SugarColumn(ColumnDescription = "业务模块", Length = 100)]
    public string Module { get; set; } = string.Empty;
    /// <summary>
    /// 执行操作 对应控制器方法名称
    /// </summary>
    [SugarColumn(ColumnDescription = "操作名称", Length = 100)]
    public string Action { get; set; } = string.Empty;
    /// <summary>
    /// 认证用户标识 未登录时为空
    /// </summary>
    [SugarColumn(ColumnDescription = "用户标识", IsNullable = true)]
    public long? UserId { get; set; }
    /// <summary>
    /// 认证用户名 未登录时记为匿名用户
    /// </summary>
    [SugarColumn(ColumnDescription = "用户名", Length = 200)]
    public string UserName { get; set; } = "anonymous";
    #endregion

    #region 请求与结果
    /// <summary>
    /// 请求方法
    /// </summary>
    [SugarColumn(ColumnDescription = "请求方法", Length = 10)]
    public string HttpMethod { get; set; } = string.Empty;
    /// <summary>
    /// 请求路径 不包含查询参数
    /// </summary>
    [SugarColumn(ColumnDescription = "请求路径", ColumnDataType = "text")]
    public string RequestPath { get; set; } = string.Empty;
    /// <summary>
    /// 客户端连接地址 未配置信任代理时为直连地址
    /// </summary>
    [SugarColumn(ColumnDescription = "客户端地址", Length = 100)]
    public string ClientIp { get; set; } = string.Empty;
    /// <summary>
    /// 请求链路标识 与响应和程序日志关联
    /// </summary>
    [SugarColumn(ColumnDescription = "请求链路标识", Length = 200)]
    public string TraceId { get; set; } = string.Empty;
    /// <summary>
    /// 最终响应状态码
    /// </summary>
    [SugarColumn(ColumnDescription = "响应状态码")]
    public int StatusCode { get; set; }
    /// <summary>
    /// 是否返回成功状态
    /// </summary>
    [SugarColumn(ColumnDescription = "是否成功")]
    public bool IsSuccess { get; set; }
    /// <summary>
    /// 请求处理耗时 单位毫秒
    /// </summary>
    [SugarColumn(ColumnName = "elapsed_ms", ColumnDescription = "耗时毫秒")]
    public long ElapsedMilliseconds { get; set; }
    #endregion
}
