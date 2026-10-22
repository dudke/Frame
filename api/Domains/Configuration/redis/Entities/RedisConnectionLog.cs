// 页面路由 /configuration/redis
using API.Common.Entities;
using SqlSugar;
using System.Text.Json.Serialization;

namespace API.Domains.Logs.Entities;

/// <summary>
/// Redis 手动连接测试历史 不保存认证凭据
/// </summary>
[SugarTable("log_redis_connection")]
[SugarIndex("ix_redis_connection_time", nameof(CreatedAt), OrderByType.Desc)]
public sealed class RedisConnectionLog : BaseEntity
{
    /// <summary>
    /// 连接主机
    /// </summary>
    [SugarColumn(ColumnDescription = "连接主机", Length = 200)] public string Host { get; set; } = "";
    /// <summary>
    /// 端口
    /// </summary>
    [SugarColumn(ColumnDescription = "端口")] public int Port { get; set; }
    /// <summary>
    /// 数据库编号
    /// </summary>
    [SugarColumn(ColumnDescription = "数据库编号")] public int Database { get; set; }
    /// <summary>
    /// 加密连接
    /// </summary>
    [SugarColumn(ColumnDescription = "加密连接")] public bool Ssl { get; set; }
    /// <summary>
    /// 操作人
    /// </summary>
    [SugarColumn(ColumnDescription = "操作人", Length = 100)] public string ActorName { get; set; } = "";
    /// <summary>
    /// 连接结果
    /// </summary>
    [SugarColumn(ColumnDescription = "连接结果")] public bool IsSuccess { get; set; }
    /// <summary>
    /// 耗时毫秒
    /// </summary>
    [SugarColumn(ColumnDescription = "耗时毫秒")] public long ElapsedMilliseconds { get; set; }
    /// <summary>
    /// 结果说明
    /// </summary>
    [SugarColumn(ColumnDescription = "结果说明", Length = 500)] public string Result { get; set; } = "";
}
