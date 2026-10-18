using API.Common.Services;
using API.Domains.Platform.Entities;
using Microsoft.Extensions.Caching.Distributed;
using StackExchange.Redis;

namespace API.Infrastructure;

/// <summary>
/// 绝对过期 Redis 缓存 与 IAppCache 的 TTL 约定一致
/// </summary>
/// <param name="connection">Redis 或数据库连接</param>
public sealed class RedisCacheAdapter(IConnectionMultiplexer connection) : IDistributedCache
{
    /// <summary>
    /// 当前已配置 Redis 连接对应的数据库
    /// </summary>
    private IDatabase Database => connection.GetDatabase();
    /// <summary>
    /// 同步读取 Redis 缓存原始字节
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    public byte[]? Get(string key) => (byte[]?)Database.StringGet(key);
    /// <summary>
    /// 异步读取 Redis 缓存原始字节 未命中返回 null
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="token">取消令牌</param>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public async Task<byte[]?> GetAsync(string key, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        return (byte[]?)await Database.StringGetAsync(key);
    }
    /// <summary>
    /// 同步写入原始字节及绝对过期策略
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="value">待保存的值</param>
    /// <param name="options">配置或查询限制</param>
    public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => Database.StringSet(key, value, Expiry(options));
    /// <summary>
    /// 异步写入原始字节及绝对过期策略
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="value">待保存的值</param>
    /// <param name="options">配置或查询限制</param>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        await Database.StringSetAsync(key, value, Expiry(options));
    }
    /// <summary>
    /// 将缓存配置转换为 Redis 绝对过期策略 拒绝滑动过期
    /// </summary>
    /// <param name="options">配置或查询限制</param>
    /// <returns>Redis 绝对过期策略</returns>
    private static Expiration Expiry(DistributedCacheEntryOptions options)
    {
        if (options.SlidingExpiration is not null) throw new NotSupportedException("Redis 适配器只支持绝对过期，请使用 IAppCache");
        var lifetime = options.AbsoluteExpirationRelativeToNow ?? (options.AbsoluteExpiration - DateTimeOffset.UtcNow);
        return lifetime is { } ttl ? new Expiration(ttl) : Expiration.Persist;
    }
    /// <summary>
    /// 绝对过期缓存无需续期 此方法不修改有效期
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    public void Refresh(string key) { }
    /// <summary>
    /// 绝对过期缓存无需续期 仅校验取消状态
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public Task RefreshAsync(string key, CancellationToken token = default) { token.ThrowIfCancellationRequested(); return Task.CompletedTask; }
    /// <summary>
    /// 同步删除 Redis 缓存键
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    public void Remove(string key) => Database.KeyDelete(key);
    /// <summary>
    /// 异步删除 Redis 缓存键
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task RemoveAsync(string key, CancellationToken token = default) { token.ThrowIfCancellationRequested(); await Database.KeyDeleteAsync(key); }
}

/// <summary>
/// Redis SET NX 租约锁释放校验随机所有者 避免误删后续持有者的锁
/// </summary>
/// <param name="connection">Redis 或数据库连接</param>
/// <param name="organization">已验证的当前组织上下文</param>
/// <param name="configuration">应用配置</param>
public sealed class RedisDistributedLock(IConnectionMultiplexer connection, OrganizationContext organization, IConfiguration configuration) : IDistributedLock
{
    /// <summary>
    /// 通过 SET NX 获取带所有者标识的租约锁 被占用时返回 null
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="lease">锁租约有效期</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>锁句柄 被占用时返回空 使用 await using 释放</returns>
    public async Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan lease, CancellationToken cancellationToken = default)
    {
        if (lease <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(lease));
        cancellationToken.ThrowIfCancellationRequested();
        var name = $"{configuration["Infrastructure:KeyPrefix"] ?? "Frame"}:org:{organization.RequiredId}:lock:{key}";
        var owner = Guid.NewGuid().ToString("N");
        var database = connection.GetDatabase();
        return await database.StringSetAsync(name, owner, lease, When.NotExists) ? new Handle(database, name, owner) : null;
    }
    /// <summary>
    /// 持有分布式锁的释放句柄 只释放当前所有者的锁
    /// </summary>
    private sealed class Handle(IDatabase database, string key, string owner) : IAsyncDisposable
    {
        /// <summary>
        /// 当前锁句柄是否已释放 防止重复释放
        /// </summary>
        private int disposed;
        /// <summary>
        /// 只释放当前句柄持有的锁 避免删除已被其他实例获取的锁
        /// </summary>
        /// <returns>异步释放完成任务</returns>
        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            await database.ScriptEvaluateAsync("if redis.call('get',KEYS[1]) == ARGV[1] then return redis.call('del',KEYS[1]) else return 0 end",
                [(RedisKey)key], [(RedisValue)owner]);
        }
    }
}
