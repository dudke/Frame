// 页面路由 /
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Dashboard.Entities;

/// <summary>
/// 按组织和日期聚合的接口访问统计
/// </summary>
[SugarTable("log_request_daily", TableDescription = "接口访问日统计")]
[SugarIndex("ux_request_daily", nameof(OrganizationId), OrderByType.Asc, nameof(Day), OrderByType.Asc, true)]
public sealed class RequestDaily : BaseEntity
{
    /// <summary>
    /// 网页接口次数 从分端采集启用后累计
    /// </summary>
    [SugarColumn(ColumnDescription = "网页接口次数", DefaultValue = "0")]
    public long WebRequests { get; set; }
    /// <summary>
    /// 网页失败次数 从分端采集启用后累计
    /// </summary>
    [SugarColumn(ColumnDescription = "网页失败次数", DefaultValue = "0")]
    public long WebFailures { get; set; }
    /// <summary>
    /// 网页读取正文流量字节 从分端采集启用后累计
    /// </summary>
    [SugarColumn(ColumnDescription = "网页读取正文流量字节", DefaultValue = "0")]
    public long WebReceivedBytes { get; set; }
    /// <summary>
    /// 网页响应正文流量字节 从分端采集启用后累计
    /// </summary>
    [SugarColumn(ColumnDescription = "网页响应正文流量字节", DefaultValue = "0")]
    public long WebSentBytes { get; set; }
    /// <summary>
    /// 小程序接口次数 从分端采集启用后累计
    /// </summary>
    [SugarColumn(ColumnDescription = "小程序接口次数", DefaultValue = "0")]
    public long MiniProgramRequests { get; set; }
    /// <summary>
    /// 小程序失败次数 从分端采集启用后累计
    /// </summary>
    [SugarColumn(ColumnDescription = "小程序失败次数", DefaultValue = "0")]
    public long MiniProgramFailures { get; set; }
    /// <summary>
    /// 小程序读取正文流量字节 从分端采集启用后累计
    /// </summary>
    [SugarColumn(ColumnDescription = "小程序读取正文流量字节", DefaultValue = "0")]
    public long MiniProgramReceivedBytes { get; set; }
    /// <summary>
    /// 小程序响应正文流量字节 从分端采集启用后累计
    /// </summary>
    [SugarColumn(ColumnDescription = "小程序响应正文流量字节", DefaultValue = "0")]
    public long MiniProgramSentBytes { get; set; }
    /// <summary>
    /// 统计日期 使用 UTC 日界线
    /// </summary>
    [SugarColumn(ColumnDescription = "统计日期", ColumnDataType = "timestamp with time zone")]
    public DateTime Day { get; set; }
    /// <summary>
    /// 接口访问次数
    /// </summary>
    [SugarColumn(ColumnDescription = "接口访问次数")]
    public long Requests { get; set; }
    /// <summary>
    /// 失败访问次数
    /// </summary>
    [SugarColumn(ColumnDescription = "失败访问次数")]
    public long Failures { get; set; }
}
