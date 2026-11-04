using Microsoft.Extensions.Caching.Distributed;
using StackExchange.Redis;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace API.Infrastructure;

/// <summary>只缓存可重建的查询结果；范围由调用方提供，Redis 故障时回源。</summary>
public sealed class ReadCache(IDistributedCache cache, IConfiguration configuration, ILogger<ReadCache> logger, IConnectionMultiplexer? connection = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly string prefix = (configuration["Infrastructure:KeyPrefix"] ?? "Frame") + ":read:v1:"
        + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(configuration.GetConnectionString("Default") ?? "")));

    /// <summary>按数据范围、查询条件及版本读取缓存，不缓存认证或授权结果。</summary>
    public async Task<T> GetAsync<T>(string scope, object query, TimeSpan lifetime, Func<Task<T>> load)
    {
        if (connection is not null && !connection.IsConnected) return await load();
        var available = true;
        var key = prefix + ":" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            scope + ":" + JsonSerializer.Serialize(query, Json))));
        try
        {
            var bytes = await cache.GetAsync(key);
            if (bytes is not null && JsonSerializer.Deserialize<T>(bytes, Json) is { } value) return value;
        }
        catch (Exception error) when (error is RedisException or TimeoutException or JsonException)
        {
            available = error is JsonException;
            logger.LogWarning(error, "查询缓存读取失败，回源数据库 Scope={Scope}", scope);
        }

        var result = await load();
        if (!available) return result;
        try
        {
            await cache.SetAsync(key, JsonSerializer.SerializeToUtf8Bytes(result, Json),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = lifetime });
        }
        catch (Exception error) when (error is RedisException or TimeoutException)
        {
            logger.LogWarning(error, "查询缓存写入失败，返回数据库结果 Scope={Scope}", scope);
        }
        return result;
    }
}
