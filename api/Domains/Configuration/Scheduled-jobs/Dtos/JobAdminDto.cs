// 页面路由 /configuration/scheduled-jobs
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Configuration.Dtos;

/// <summary>
/// 任务维护输入 Cron 使用 Quartz 六或七字段表达式
/// </summary>
/// <param name="Code">组织内业务编码</param>
/// <param name="Name">名称</param>
/// <param name="Cron">Quartz 六或七字段 Cron 表达式</param>
/// <param name="TimeZone">任务运行时区 支持 正八区 等 UTC 偏移</param>
/// <param name="Task">已注册的任务处理器编码</param>
/// <param name="Payload">待发送的 JSON 载荷</param>
/// <param name="Enabled">是否启用</param>
/// <param name="TaskGroup">任务组名称 可重复</param>
/// <param name="UpdatedAt">读取时的并发版本 更新时必须携带</param>
public sealed record ManagedJobInput([Required, StringLength(100)] string Code, [Required, StringLength(100)] string Name,
    [Required, StringLength(100)] string Cron, [Required, StringLength(100)] string TimeZone,
    [Required] string Task, [Required, StringLength(100000)] string Payload, bool Enabled, [StringLength(100)] string TaskGroup = "默认任务组", DateTime? UpdatedAt = null);
