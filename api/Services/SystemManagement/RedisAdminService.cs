using API.Entities;
using API.Repositories;
using API.Tools.Common;
using Microsoft.AspNetCore.DataProtection;
using StackExchange.Redis;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Security.Claims;
namespace API.Services;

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
public sealed record RedisConfigInput([Required, StringLength(200)] string Host, [Range(1,65535)] int Port,
    [Range(0,15)] int Database, bool Ssl, [StringLength(100)] string User, [StringLength(1000)] string? Password, bool Enabled);
/// <summary>
/// 基础写入测试参数 过期时间由输入校验限制
/// </summary>
/// <param name="Key">业务键或组织文件键</param>
/// <param name="Value">待保存的值</param>
/// <param name="TtlSeconds">测试键有效期 单位秒</param>
public sealed record RedisValueInput([Required, StringLength(100)] string Key, [Required(AllowEmptyStrings = true), StringLength(10000)] string Value,
    [Range(1,86400)] int TtlSeconds = 60);

/// <summary>
/// 组织 Redis 配置持久化与连接 基础读写测试
/// </summary>
/// <param name="repository">组织数据访问仓储</param>
/// <param name="protection">凭据数据保护服务</param>
/// <param name="organization">已验证的当前组织上下文</param>
/// <param name="http">当前 HTTP 请求访问器</param>
/// <param name="logger">结构化日志记录器</param>
/// <param name="audit">业务操作审计服务</param>
public sealed class RedisAdminService(IntegrationAdminRepository repository, IDataProtectionProvider protection,
    OrganizationContext organization, IHttpContextAccessor http, ILogger<RedisAdminService> logger, SystemInfrastructureService audit)
{
    private IDataProtector Protector => protection.CreateProtector("Frame.Redis.Password.v1");
    /// <summary>
    /// 读取配置并隐藏密码 只返回凭据是否存在
    /// </summary>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<object> ConfigAsync()
    {
        var row = await repository.FirstAsync<RedisConnectionSetting>() ?? new RedisConnectionSetting();
        return new { row.Host, row.Port, row.Database, row.Ssl, row.User, row.Enabled, hasPassword = row.ProtectedPassword.Length > 0 };
    }
    /// <summary>
    /// 保存当前组织连接配置 空密码保持原凭据
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SaveAsync(RedisConfigInput input)
    {
        if (input.Host.Contains('/') || input.Host.Contains(',') || input.Host.Any(char.IsWhiteSpace)) throw new BusinessException("请输入主机名或IP，不要填写URL或连接字符串");
        var row = await repository.FirstAsync<RedisConnectionSetting>() ?? new RedisConnectionSetting();
        row.Host = input.Host; row.Port = input.Port; row.Database = input.Database; row.Ssl = input.Ssl; row.User = input.User; row.Enabled = input.Enabled;
        if (!string.IsNullOrEmpty(input.Password)) row.ProtectedPassword = Protector.Protect(input.Password);
        await repository.SaveAsync(row, CurrentUser.ActorId(http.HttpContext));
        await audit.AuditAsync("redis:configure", "default");
    }
    /// <summary>
    /// 根据当前组织数据库配置建立 Redis 连接
    /// </summary>
    /// <param name="token">取消令牌</param>
    /// <param name="setting">本次测试固定使用的配置快照</param>
    /// <returns>可复用的 Redis 连接</returns>
    public async Task<ConnectionMultiplexer> ConnectAsync(CancellationToken token, RedisConnectionSetting? setting = null)
    {
        var row = setting ?? await repository.FirstAsync<RedisConnectionSetting>();
        if (row is null || !row.Enabled) throw new BusinessException("请保存并启用当前组织的Redis配置", HttpStatusCode.Conflict);
        var options = new ConfigurationOptions { AbortOnConnectFail = true, ConnectTimeout = 5000, SyncTimeout = 5000,
            AsyncTimeout = 5000, ConnectRetry = 0, DefaultDatabase = row.Database, Ssl = row.Ssl, User = row.User,
            Password = row.ProtectedPassword.Length == 0 ? null : Protector.Unprotect(row.ProtectedPassword) };
        options.EndPoints.Add(row.Host, row.Port);
        token.ThrowIfCancellationRequested();
        return await ConnectionMultiplexer.ConnectAsync(options);
    }
    /// <summary>
    /// 执行连接探测并返回耗时
    /// </summary>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<object> TestAsync(CancellationToken token)
    {
        var row = await repository.FirstAsync<RedisConnectionSetting>();
        var record = new RedisConnectionLog { Host = row?.Host ?? "", Port = row?.Port ?? 0,
            Database = row?.Database ?? 0, Ssl = row?.Ssl ?? false,
            ActorName = http.HttpContext?.User.FindFirstValue(ClaimTypes.Name) ?? "" };
        var watch = Stopwatch.StartNew();
        try
        {
            if (row is null || !row.Enabled) throw new BusinessException("请保存并启用当前组织的Redis配置", HttpStatusCode.Conflict);
            using var redis = await ConnectAsync(token, row);
            var latency = await redis.GetDatabase().PingAsync();
            record.IsSuccess = true;
            record.Result = "连接成功";
            return new { success = true, milliseconds = latency.TotalMilliseconds };
        }
        catch (OperationCanceledException) { record.Result = "测试已取消"; throw; }
        catch (BusinessException) { record.Result = "配置未保存或未启用"; throw; }
        catch (Exception error)
        {
            logger.LogWarning(error, "Redis连接测试失败");
            record.Result = "连接或认证失败 请检查主机端口及凭据";
            throw new BusinessException("Redis连接或认证失败，请检查主机、端口和凭据");
        }
        finally
        {
            // 成功失败均保存安全摘要 不写入密码或底层连接异常内容
            record.ElapsedMilliseconds = watch.ElapsedMilliseconds;
            await repository.SaveAsync(record, CurrentUser.ActorId(http.HttpContext));
        }
    }
    /// <summary>
    /// 分页查询当前组织连接测试历史
    /// </summary>
    /// <param name="page">页码</param>
    /// <param name="pageSize">每页数量</param>
    /// <param name="filters">统一字段查询条件</param>
    /// <returns>连接测试历史分页结果</returns>
    public Task<PageResponse<RedisConnectionLog>> HistoryAsync(int page, int pageSize, string? filters) =>
        repository.PageAsync<RedisConnectionLog>(page, pageSize, x => true, filters);

    private string TestKey(string key) => $"Frame:org:{organization.RequiredId}:diagnostic:{SystemInfrastructureService.Code(key)}";
    /// <summary>
    /// 在当前组织测试键空间写入值和有效期
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task WriteAsync(RedisValueInput input, CancellationToken token)
    {
        using var redis = await ConnectAsync(token);
        await redis.GetDatabase().StringSetAsync(TestKey(input.Key), input.Value, TimeSpan.FromSeconds(input.TtlSeconds));
    }
    /// <summary>
    /// 读取当前组织测试键 返回存在状态与内容
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<object> ReadAsync(string key, CancellationToken token)
    {
        using var redis = await ConnectAsync(token);
        var value = await redis.GetDatabase().StringGetAsync(TestKey(key));
        return new { exists = value.HasValue, value = value.HasValue ? value.ToString() : null };
    }
}
