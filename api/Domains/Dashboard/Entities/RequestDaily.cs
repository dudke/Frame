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
