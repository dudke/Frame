// 页面路由 /configuration/scheduled-jobs
using API.Common.Entities;
using SqlSugar;
using System.Text.Json.Serialization;

namespace API.Domains.Configuration.Entities;

/// <summary>
/// 持久化任务定义 启动后用于恢复 Quartz 调度
/// </summary>
[SugarTable("sys_scheduled_job")]
[SugarIndex("ux_scheduled_job_code", nameof(Code), OrderByType.Asc, true)]
public sealed class ManagedScheduledJob : BaseEntity
{
    /// <summary>
    /// 任务组
    /// </summary>
    [SugarColumn(ColumnDescription = "任务组", Length = 100, DefaultValue = "'默认任务组'")] public string TaskGroup { get; set; } = "默认任务组";
    /// <summary>
    /// 编码
    /// </summary>
    [SugarColumn(ColumnDescription = "编码", Length = 100)] public string Code { get; set; } = "";
    /// <summary>
    /// 任务名称
    /// </summary>
    [SugarColumn(ColumnDescription = "任务名称", Length = 100)] public string Name { get; set; } = "";
    /// <summary>
    /// Cron表达式
    /// </summary>
    [SugarColumn(ColumnDescription = "Cron表达式", Length = 100)] public string Cron { get; set; } = "0 */5 * * * ?";
    /// <summary>
    /// 时区
    /// </summary>
    [SugarColumn(ColumnDescription = "时区", Length = 100)] public string TimeZone { get; set; } = "+8";
    /// <summary>
    /// 处理器
    /// </summary>
    [SugarColumn(ColumnDescription = "处理器", Length = 40)] public string Task { get; set; } = "heartbeat";
    /// <summary>
    /// 任务参数
    /// </summary>
    [SugarColumn(ColumnDescription = "任务参数", ColumnDataType = "text")] public string Payload { get; set; } = "{}";
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")] public bool Enabled { get; set; } = true;
}
