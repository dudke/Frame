using API.Common.Services;
using API.Domains.Platform.Entities;
using Microsoft.Extensions.Caching.Distributed;
using Npgsql;
using System.Text.Json;

namespace API.Infrastructure;

/// <summary>
/// 按组织隔离的 JSON 缓存契约
/// </summary>
public interface IAppCache
{
    /// <summary>
    /// 读取缓存 未命中返回默认值
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <typeparam name="T">业务实体或消息数据类型</typeparam>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    /// <summary>
    /// 保存缓存与绝对有效期
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="value">待保存的值</param>
    /// <param name="lifetime">缓存有效期</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    Task SetAsync<T>(string key, T value, TimeSpan lifetime, CancellationToken cancellationToken = default);
    /// <summary>
    /// 删除指定缓存
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>
/// JSON 缓存抽象 键强制包含应用及当前组织前缀
/// </summary>
/// <param name="cache">分布式缓存适配器</param>
/// <param name="organization">已验证的当前组织上下文</param>
/// <param name="configuration">应用配置</param>
public sealed class OrganizationCache(IDistributedCache cache, OrganizationContext organization, IConfiguration configuration) : IAppCache
{
    /// <summary>
    /// 构造带应用及组织前缀的业务缓存键
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <returns>处理后的字符串</returns>
    private string Key(string key) => $"{configuration["Infrastructure:KeyPrefix"] ?? "Frame"}:org:{organization.RequiredId}:cache:{key}";
    /// <summary>
    /// 读取组织缓存并反序列化 键不存在时返回默认值
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <typeparam name="T">业务实体或消息数据类型</typeparam>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var bytes = await cache.GetAsync(Key(key), cancellationToken);
        return bytes is null ? default : JsonSerializer.Deserialize<T>(bytes);
    }
    /// <summary>
    /// 以绝对有效期保存 JSON 缓存 拒绝非正有效期
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="value">待保存的值</param>
    /// <param name="lifetime">缓存有效期</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public Task SetAsync<T>(string key, T value, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        if (lifetime <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(lifetime));
        return cache.SetAsync(Key(key), JsonSerializer.SerializeToUtf8Bytes(value), new DistributedCacheEntryOptions
            { AbsoluteExpirationRelativeToNow = lifetime }, cancellationToken);
    }
    /// <summary>
    /// 删除当前组织缓存键
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public Task RemoveAsync(string key, CancellationToken cancellationToken = default) => cache.RemoveAsync(Key(key), cancellationToken);
}

/// <summary>
/// 分布式互斥锁契约 调用者必须异步释放锁句柄
/// </summary>
public interface IDistributedLock
{
    /// <summary>
    /// 返回 null 表示锁被占用释放必须 await using lease 仅用于 Redis
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="lease">锁租约有效期</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>锁句柄 被占用时返回空 使用 await using 释放</returns>
    Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan lease, CancellationToken cancellationToken = default);
}

/// <summary>
/// 未启用 Redis 时使用 PostgreSQL 会话锁 仍支持多个服务进程
/// </summary>
/// <param name="factory">数据库连接工厂</param>
/// <param name="organization">已验证的当前组织上下文</param>
/// <param name="configuration">应用配置</param>
public sealed class PostgresDistributedLock(DatabaseFactory factory, OrganizationContext organization, IConfiguration configuration) : IDistributedLock
{
    /// <summary>
    /// 尝试获取组织锁 被占用时返回 null 使用 await using 释放
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="lease">锁租约有效期</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>锁句柄 被占用时返回空 使用 await using 释放</returns>
    public async Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan lease, CancellationToken cancellationToken = default)
    {
        if (lease <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(lease));
        var connection = new NpgsqlConnection(factory.ConnectionString(factory.CatalogName, false));
        try
        {
            await connection.OpenAsync(cancellationToken);
            var name = $"{configuration["Infrastructure:KeyPrefix"] ?? "Frame"}:org:{organization.RequiredId}:lock:{key}";
            await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(hashtextextended(@key, 0))", connection);
            command.Parameters.AddWithValue("key", name);
            if ((bool)(await command.ExecuteScalarAsync(cancellationToken))!) return new Handle(connection);
            await connection.DisposeAsync();
            return null;
        }
        catch { await connection.DisposeAsync(); throw; }
    }
    /// <summary>
    /// 持有分布式锁的释放句柄 只释放当前所有者的锁
    /// </summary>
    private sealed class Handle(NpgsqlConnection connection) : IAsyncDisposable
    {
        // 非池化会话断开后 PostgreSQL 自动释放该会话的锁
        /// <summary>
        /// 释放专用 PostgreSQL 连接 同时释放该会话持有的锁
        /// </summary>
        /// <returns>异步释放完成任务</returns>
        public ValueTask DisposeAsync() => connection.DisposeAsync();
    }
}
