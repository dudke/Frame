// 页面路由 /configuration/rabbitmq
using API.Common.Entities;
using SqlSugar;
using System.Text.Json.Serialization;
namespace API.Domains.Configuration.Entities;

/// <summary>
/// 组织消息队列连接及加密凭据
/// </summary>
[SugarTable("sys_rabbitmq_connection")]
[SugarIndex("ux_rabbitmq_connection_code", nameof(Code), OrderByType.Asc, true)]
public sealed class RabbitMqConnection : BaseEntity
{
    /// <summary>
    /// 配置编码
    /// </summary>
    [SugarColumn(ColumnDescription = "配置编码", Length = 40)] public string Code { get; set; } = "default";
    /// <summary>
    /// 配置显示名称
    /// </summary>
    [SugarColumn(ColumnDescription = "配置名称", Length = 100)] public string Name { get; set; } = "Local RabbitMQ";
    /// <summary>
    /// 服务器地址
    /// </summary>
    [SugarColumn(ColumnDescription = "服务地址", Length = 200)] public string Host { get; set; } = "127.0.0.1";
    /// <summary>
    /// AMQP 消息端口
    /// </summary>
    [SugarColumn(ColumnDescription = "AMQP消息端口")] public int AmqpPort { get; set; } = 5672;
    /// <summary>
    /// HTTP 管理端口
    /// </summary>
    [SugarColumn(ColumnDescription = "管理端口")] public int ManagementPort { get; set; } = 15672;
    /// <summary>
    /// 消息队列虚拟主机
    /// </summary>
    [SugarColumn(ColumnDescription = "虚拟主机", Length = 200)] public string VirtualHost { get; set; } = "/";
    /// <summary>
    /// 认证用户名
    /// </summary>
    [SugarColumn(ColumnDescription = "认证用户名", Length = 100)] public string UserName { get; set; } = "dev";
    /// <summary>
    /// 加密密码 不通过接口返回
    /// </summary>
    [JsonIgnore, SugarColumn(ColumnDescription = "加密密码", ColumnDataType = "text")] public string ProtectedPassword { get; set; } = "";
    /// <summary>
    /// 管理接口 HTTPS 开关
    /// </summary>
    [SugarColumn(ColumnDescription = "管理接口HTTPS")] public bool Https { get; set; }
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")] public bool Enabled { get; set; } = true;
    /// <summary>
    /// 组织最后选择的默认连接
    /// </summary>
    [SugarColumn(ColumnDescription = "默认配置")] public bool IsDefault { get; set; }
    /// <summary>
    /// 最近测试通过时间
    /// </summary>
    [SugarColumn(ColumnDescription = "测试通过时间", IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? VerifiedAt { get; set; }
}
