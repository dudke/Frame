// 页面路由 /logs/job-logs
using API.Common.Entities;
using SqlSugar;
using System.Text.Json.Serialization;

namespace API.Domains.Logs.Entities;

/// <summary>
/// 任务每次执行的状态 结果和起止时间
/// </summary>
[SugarTable("log_scheduled_job_run")]
[SugarIndex("ix_job_run_time", nameof(CreatedAt), OrderByType.Desc)]
public sealed class ScheduledJobRun : BaseEntity
{
    /// <summary>
    /// 任务标识
    /// </summary>
    [SugarColumn(ColumnDescription = "任务标识")] public long JobId { get; set; }
    /// <summary>
    /// 任务名称
    /// </summary>
    [SugarColumn(ColumnDescription = "任务名称", Length = 100)] public string JobName { get; set; } = "";
    /// <summary>
    /// 触发方式
    /// </summary>
    [SugarColumn(ColumnDescription = "触发方式", Length = 40)] public string Trigger { get; set; } = "Cron";
    /// <summary>
    /// 状态
    /// </summary>
    [SugarColumn(ColumnDescription = "状态", Length = 40)] public string Status { get; set; } = "Running";
    /// <summary>
    /// 结果说明
    /// </summary>
    [SugarColumn(ColumnDescription = "结果说明", ColumnDataType = "text")] public string Result { get; set; } = "";
    /// <summary>
    /// 结束时间
    /// </summary>
    [SugarColumn(ColumnDescription = "结束时间", IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? CompletedAt { get; set; }
    /// <summary>
    /// 耗时毫秒
    /// </summary>
    [SugarColumn(ColumnDescription = "耗时毫秒")] public long ElapsedMilliseconds { get; set; }
}
