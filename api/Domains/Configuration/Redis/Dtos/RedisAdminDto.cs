// 页面路由 /configuration/redis
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Configuration.Dtos;

/// <summary>
/// Redis 连接配置输入 密码仅用于加密保存
/// </summary>
/// <param name="Host">服务器主机地址</param>
/// <param name="Port">服务器端口</param>
/// <param name="Database">目标数据库连接或名称</param>
/// <param name="Ssl">是否使用 SSL 加密连接</param>
/// <param name="User">Redis 认证用户名</param>
/// <param name="Password">待加密保存的密码 留空保留已有凭据</param>
/// <param name="Enabled">是否启用</param>
/// <param name="Code">配置编码 空字符串表示新增</param>
/// <param name="Name">连接别名</param>
/// <param name="UpdatedAt">读取时的并发版本 更新时必须携带</param>
public sealed record RedisConfigInput([Required, StringLength(200)] string Host, [Range(1,65535)] int Port,
    [Range(0,15)] int Database, bool Ssl, [StringLength(100)] string User, [StringLength(1000)] string? Password, bool Enabled,
    [StringLength(40)] string? Code = null, [StringLength(100)] string Name = "Local Redis", DateTime? UpdatedAt = null);

/// <summary>
/// 基础写入测试参数 过期时间由输入校验限制
/// </summary>
/// <param name="Key">业务键或组织文件键</param>
/// <param name="Value">待保存的值</param>
/// <param name="TtlSeconds">测试键有效期 单位秒</param>
public sealed record RedisValueInput([Required, StringLength(100)] string Key, [Required(AllowEmptyStrings = true), StringLength(10000)] string Value,
    [Range(1,86400)] int TtlSeconds = 60);
