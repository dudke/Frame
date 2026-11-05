using StackExchange.Redis;

namespace API.Infrastructure;

/// <summary>应用缓存的真实连接状态；启动预连接与只读 PING 不修改业务数据。</summary>
public sealed class RedisRuntimeStatus(IServiceProvider services, IConfiguration configuration, ILogger<RedisRuntimeStatus> logger) : IHostedService
{
    /// <summary>不返回连接地址、密码或底层异常。</summary>
    public async Task<RedisRuntimeSnapshot> SnapshotAsync(CancellationToken token = default)
    {
        if (!configuration.GetValue<bool>("Infrastructure:Redis:Enabled")) return new(false, false, null, false, null);
        var options = ConfigurationOptions.Parse(configuration["Infrastructure:Redis:ConnectionString"]!);
        try
        {
            var connection = services.GetRequiredService<IConnectionMultiplexer>();
            if (!connection.IsConnected) return new(true, false, options.DefaultDatabase ?? 0, options.Ssl, null);
            var elapsed = await connection.GetDatabase().PingAsync().WaitAsync(TimeSpan.FromSeconds(2), token);
            return new(true, true, options.DefaultDatabase ?? 0, options.Ssl, elapsed.TotalMilliseconds);
        }
        catch (Exception error) when (error is RedisException or TimeoutException)
        {
            logger.LogWarning("应用 Redis 状态检查失败 ErrorType={ErrorType}", error.GetType().Name);
            return new(true, false, options.DefaultDatabase ?? 0, options.Ssl, null);
        }
    }

    /// <summary>启动时建立共享连接，让首个业务请求不再负责初始化 Redis。</summary>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var state = await SnapshotAsync(cancellationToken);
        if (!state.Enabled) return;
        if (state.Connected) logger.LogInformation("应用 Redis 连接成功 Database={Database} LatencyMs={LatencyMs} StartupMs={StartupMs}", state.Database, state.Milliseconds, watch.ElapsedMilliseconds);
        else logger.LogWarning("应用 Redis 暂未连接，缓存查询将回源数据库 StartupMs={StartupMs}", watch.ElapsedMilliseconds);
    }

    /// <summary>共享连接由依赖注入容器统一释放。</summary>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>不含凭据的应用 Redis 状态。</summary>
public sealed record RedisRuntimeSnapshot(bool Enabled, bool Connected, int? Database, bool Ssl, double? Milliseconds);
