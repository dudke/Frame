using System.Diagnostics;
using API.Common.Services;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Quartz;

namespace API.Infrastructure;

/// <summary>后台完成数据库同步；只有成功后才开放业务和定时任务。</summary>
public sealed class DatabaseStartup(IServiceScopeFactory scopes, IConfiguration configuration,
    IHostApplicationLifetime lifetime, ILogger<DatabaseStartup> logger) : BackgroundService
{
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>数据库初始化是否已成功完成。</summary>
    public bool IsReady => ready.Task.IsCompletedSuccessfully;

    /// <summary>等待同步成功或应用停止。</summary>
    public Task WaitReadyAsync(CancellationToken token) => ready.Task.WaitAsync(token);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // CodeFirst 包含同步工作，先让主机继续启动并监听健康探针。
        await Task.Yield();
        try
        {
            if (configuration.GetValue<bool>("Database:MigrateOnStartup"))
            {
                using var scope = scopes.CreateScope();
                var watch = Stopwatch.StartNew();
                await scope.ServiceProvider.GetRequiredService<DatabaseSchemaSynchronizer>().SynchronizeAsync();
                logger.LogInformation("数据库结构同步耗时 {ElapsedMs} 毫秒", watch.ElapsedMilliseconds);
                watch.Restart();
                await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync();
                logger.LogInformation("数据库基础数据初始化耗时 {ElapsedMs} 毫秒", watch.ElapsedMilliseconds);
            }
            stoppingToken.ThrowIfCancellationRequested();
            ready.TrySetResult();
            logger.LogInformation("数据库初始化完成，业务已就绪");
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            ready.TrySetCanceled(stoppingToken);
        }
        catch (Exception exception)
        {
            logger.LogCritical(exception, "数据库初始化失败，应用即将停止");
            ready.TrySetException(exception);
            Environment.ExitCode = 1;
            lifetime.StopApplication();
        }
    }
}

/// <summary>数据库同步完成前报告未就绪。</summary>
public sealed class DatabaseStartupHealthCheck(DatabaseStartup startup) : IHealthCheck
{
    /// <inheritdoc />
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        => Task.FromResult(startup.IsReady ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("数据库正在初始化"));
}

/// <summary>同步成功后启动 Quartz，关闭时等待正在执行的任务。</summary>
public sealed class DatabaseReadyQuartzService(DatabaseStartup startup, ISchedulerFactory factory) : BackgroundService
{
    private IScheduler? scheduler;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        await startup.WaitReadyAsync(stoppingToken);
        scheduler = await factory.GetScheduler(stoppingToken);
        await scheduler.Start(stoppingToken);
    }

    /// <inheritdoc />
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (scheduler is not null) await scheduler.Shutdown(true, cancellationToken);
    }
}
