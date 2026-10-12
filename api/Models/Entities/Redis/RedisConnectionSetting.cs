using SqlSugar;
using System.Text.Json.Serialization;

namespace API.Entities;

/// <summary>
/// 组织 Redis 连接配置 凭据不通过接口返回
/// </summary>
[SugarTable("sys_redis_connection")]
[SugarIndex("ux_redis_connection_code", nameof(Code), OrderByType.Asc, true)]
public sealed class RedisConnectionSetting : BaseEntity
{
    /// <summary>
    /// 编码
    /// </summary>
    [SugarColumn(ColumnDescription = "编码", Length = 40)] public string Code { get; set; } = "default";
    /// <summary>
    /// 主机
    /// </summary>
    [SugarColumn(ColumnDescription = "主机", Length = 200)] public string Host { get; set; } = "localhost";
    /// <summary>
    /// 端口
    /// </summary>
    [SugarColumn(ColumnDescription = "端口")] public int Port { get; set; } = 6379;
    /// <summary>
    /// 数据库编号
    /// </summary>
    [SugarColumn(ColumnDescription = "数据库编号")] public int Database { get; set; }
    /// <summary>
    /// SSL加密
    /// </summary>
    [SugarColumn(ColumnDescription = "SSL加密")] public bool Ssl { get; set; }
    /// <summary>
    /// 用户名
    /// </summary>
    [SugarColumn(ColumnDescription = "用户名", Length = 100)] public string User { get; set; } = "";
    /// <summary>
    /// 加密凭据 使用数据保护服务加密保存 接口不返回原值
    /// </summary>
    [JsonIgnore, SugarColumn(ColumnDescription = "加密凭据", ColumnDataType = "text")] public string ProtectedPassword { get; set; } = "";
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")] public bool Enabled { get; set; }
}
