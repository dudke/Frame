// 页面路由 /configuration/rabbitmq
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Configuration.Dtos;

/// <summary>
/// 消息队列配置输入 密码留空保留原值
/// </summary>
/// <param name="Host">服务器主机</param>
/// <param name="AmqpPort">消息端口</param>
/// <param name="ManagementPort">管理端口</param>
/// <param name="VirtualHost">虚拟主机</param>
/// <param name="UserName">认证用户名</param>
/// <param name="Password">待加密的密码 留空保留原值</param>
/// <param name="Https">管理接口是否使用 HTTPS</param>
/// <param name="Enabled">连接是否启用</param>
/// <param name="Name">配置显示名称</param>
/// <param name="Code">配置编码 空值表示新增</param>
/// <param name="UpdatedAt">读取时的并发版本</param>
public sealed record RabbitMqInput([Required, StringLength(200)] string Host, [Range(1,65535)] int AmqpPort,
    [Range(1,65535)] int ManagementPort, [Required, StringLength(200)] string VirtualHost,
    [Required, StringLength(100)] string UserName, [StringLength(1000)] string? Password,
    bool Https, bool Enabled, [Required, StringLength(100)] string Name, string? Code = null, DateTime? UpdatedAt = null);

/// <summary>
/// 消息诊断参数 队列名称在服务器附加组织范围
/// </summary>
/// <param name="Queue">诊断队列别名</param>
/// <param name="Message">消息内容</param>
/// <param name="Count">读取条数</param>
/// <param name="Consume">是否消费并删除消息 默认查看后重新入队</param>
public sealed record RabbitMqMessageInput([Required, RegularExpression("^[a-zA-Z0-9_-]{1,60}$")] string Queue,
    [StringLength(10000)] string Message = "", [Range(1,10)] int Count = 1, bool Consume = false);
