using API.Common.Services;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Repositories;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;

using API.Tools.Common;
using Microsoft.AspNetCore.DataProtection;
using StackExchange.Redis;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace API.Infrastructure;

/// <summary>
/// 复用数据库配置的Redis连接 配置变化创建新连接 进程退出统一释放
/// </summary>
public sealed class OrganizationRedisPool : IDisposable
{
    /// <summary>
    /// 按目标隔离复用的 Redis 连接建立任务
    /// </summary>
    private readonly ConcurrentDictionary<string, Lazy<Task<ConnectionMultiplexer>>> connections = new();
    /// <summary>
    /// 按配置指纹复用连接 连接失败时移除缓存以允许后续重试
    /// </summary>
    /// <param name="options">配置或查询限制</param>
    /// <returns>可复用的 Redis 连接</returns>
    public async Task<ConnectionMultiplexer> GetAsync(ConfigurationOptions options)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(options.ToString(includePassword: true))));
        if (connections.Count >= 256 && !connections.ContainsKey(key)) throw new BusinessException("Redis连接配置缓存已满，请重启服务释放旧配置连接", HttpStatusCode.ServiceUnavailable);
        var lazy = connections.GetOrAdd(key, _ => new(() => ConnectionMultiplexer.ConnectAsync(options)));
        try { return await lazy.Value; }
        catch { connections.TryRemove(key, out _); throw; }
    }
    /// <summary>
    /// 释放连接池中的全部 Redis 连接
    /// </summary>
    public void Dispose()
    {
        foreach (var lazy in connections.Values)
            if (lazy.IsValueCreated && lazy.Value.IsCompletedSuccessfully) lazy.Value.Result.Dispose();
    }
}

/// <summary>
/// 启用组织数据库Redis配置时优先使用 否则沿用应用级缓存提供者
/// </summary>
/// <param name="repository">组织数据访问仓储</param>
/// <param name="pool">组织 Redis 连接池</param>
/// <param name="protection">凭据数据保护服务</param>
/// <param name="fallback">数据库未启用 Redis 时使用的缓存实现</param>
/// <param name="organization">已验证的当前组织上下文</param>
/// <param name="configuration">应用配置</param>
public sealed class DatabaseOrganizationCache(IntegrationAdminRepository repository, OrganizationRedisPool pool,
    IDataProtectionProvider protection, OrganizationCache fallback, OrganizationContext organization, IConfiguration configuration) : IAppCache
{
    /// <summary>
    /// 构造带应用及组织前缀的业务缓存键
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <returns>处理后的字符串</returns>
    private string Key(string key) => $"{configuration["Infrastructure:KeyPrefix"] ?? "Frame"}:org:{organization.RequiredId}:cache:{key}";
    /// <summary>
    /// 根据已启用的组织配置获取 Redis 数据库 未启用时返回空
    /// </summary>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    private async Task<IDatabase?> DatabaseAsync(CancellationToken token)
    {
        var row = await repository.DefaultRedisAsync();
        if (row is null || !row.Enabled) return null;
        token.ThrowIfCancellationRequested();
        var options = new ConfigurationOptions { AbortOnConnectFail = true, ConnectTimeout = 5000, ConnectRetry = 0,
            AsyncTimeout = 5000, DefaultDatabase = row.Database, Ssl = row.Ssl, User = row.User,
            Password = row.ProtectedPassword.Length == 0 ? null : protection.CreateProtector("Frame.Redis.Password.v1").Unprotect(row.ProtectedPassword) };
        options.EndPoints.Add(row.Host, row.Port);
        return (await pool.GetAsync(options)).GetDatabase();
    }
    /// <summary>
    /// 读取当前组织缓存并反序列化 未命中返回默认值
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <typeparam name="T">业务实体或消息数据类型</typeparam>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var db = await DatabaseAsync(cancellationToken);
        if (db is null) return await fallback.GetAsync<T>(key, cancellationToken);
        var value = await db.StringGetAsync(Key(key));
        return value.IsNull ? default : JsonSerializer.Deserialize<T>((byte[])value!);
    }
    /// <summary>
    /// 按组织前缀保存 JSON 数据及绝对有效期
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="value">待保存的值</param>
    /// <param name="lifetime">缓存有效期</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SetAsync<T>(string key, T value, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        if (lifetime <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(lifetime));
        var db = await DatabaseAsync(cancellationToken);
        if (db is null) { await fallback.SetAsync(key, value, lifetime, cancellationToken); return; }
        await db.StringSetAsync(Key(key), JsonSerializer.SerializeToUtf8Bytes(value), lifetime);
    }
    /// <summary>
    /// 删除当前组织缓存键
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        var db = await DatabaseAsync(cancellationToken);
        if (db is null) { await fallback.RemoveAsync(key, cancellationToken); return; }
        await db.KeyDeleteAsync(Key(key));
    }
}
