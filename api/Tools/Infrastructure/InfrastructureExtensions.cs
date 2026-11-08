using Microsoft.Extensions.Caching.Distributed;
using Quartz;
using StackExchange.Redis;
using Microsoft.AspNetCore.DataProtection;

namespace API.Infrastructure;

/// <summary>
/// 基础设施按配置选择提供者 独立于 Autofac 业务服务扫描
/// </summary>
public static class InfrastructureExtensions
{
    /// <summary>
    /// 集中注册缓存 锁 Local 存储 邮件 消息推送与 Quartz 服务
    /// </summary>
    /// <param name="services">当前依赖注入服务提供器</param>
    /// <param name="configuration">应用配置</param>
    /// <param name="environment">应用运行环境及内容根目录</param>
    /// <returns>操作处理结果</returns>
    public static IServiceCollection AddFrameInfrastructure(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment? environment = null)
    {
        services.AddMemoryCache();
        services.AddSingleton<ChatConnections>();
        services.AddDataProtection().SetApplicationName("Frame")
            .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(environment?.ContentRootPath ?? AppContext.BaseDirectory, ".secrets", "data-protection")));
        var section = configuration.GetSection("Infrastructure");
        var redisEnabled = section.GetValue<bool>("Redis:Enabled");
        var signalr = services.AddSignalR(options =>
        {
            options.KeepAliveInterval = TimeSpan.FromSeconds(15);
            options.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
        });
        services.AddSingleton<OperationLogWriter>();
        services.AddHostedService(provider => provider.GetRequiredService<OperationLogWriter>());
        if (redisEnabled)
        {
            var connectionString = section["Redis:ConnectionString"];
            if (string.IsNullOrWhiteSpace(connectionString)) throw new InvalidOperationException("启用 Redis 必须配置连接");
            services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(connectionString));
            services.AddSingleton<IDistributedCache, RedisCacheAdapter>();
            services.AddScoped<IDistributedLock, RedisDistributedLock>();
            if (section.GetValue<bool>("SignalR:RedisBackplane"))
                signalr.AddStackExchangeRedis(connectionString, options => options.Configuration.ChannelPrefix = RedisChannel.Literal((section["KeyPrefix"] ?? "Frame") + ":signalr"));
        }
        else
        {
            if (section.GetValue<bool>("SignalR:RedisBackplane")) throw new InvalidOperationException("SignalR Redis 背板要求启用 Redis");
            services.AddDistributedMemoryCache();
            services.AddScoped<IDistributedLock, PostgresDistributedLock>();
        }
        services.AddScoped<OrganizationCache>();
        services.AddScoped<ReadCache>();
        services.AddSingleton<RedisRuntimeStatus>();
        services.AddHostedService(provider => provider.GetRequiredService<RedisRuntimeStatus>());
        services.AddHttpClient("wechat-identity", client => client.Timeout = TimeSpan.FromSeconds(15))
            .RemoveAllLoggers();
        services.AddSingleton<OrganizationRedisPool>();
        services.AddScoped<IAppCache, DatabaseOrganizationCache>();
        services.AddScoped<StorageKeys>();
        services.AddScoped<IFileStorage, LocalFileStorage>();

        services.AddHttpClient("rabbitmq-management", client => { client.Timeout = TimeSpan.FromSeconds(10); client.MaxResponseContentBufferSize = 1024 * 1024; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        ValidateMessaging(section);
        services.AddTransient<IWebhookSender, HttpWebhookSender>();
        services.AddHttpClient("webhook", client => client.Timeout = TimeSpan.FromSeconds(30))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IEventBus, InProcessEventBus>();
        services.AddSingleton<ExceptionLogWriter>();
        services.AddScoped<IScheduledTask, HeartbeatTask>();
        {
            var enabled = section.GetValue<bool>("Scheduler:Enabled");
            var jobs = enabled ? section.GetSection("Scheduler:Jobs").Get<ScheduleDefinition[]>() ?? [] : [];
            if (jobs.Any(x => x.Name is "couple-reminders" or "todo-reminders")) throw new InvalidOperationException("couple-reminders 是情侣提醒保留任务名称");
            if (jobs.Select(x => x.Name).Distinct(StringComparer.Ordinal).Count() != jobs.Length) throw new InvalidOperationException("定时任务名称不可重复");
            services.AddQuartz(options =>
            {
                void Periodic<T>(string name, int seconds) where T : IJob
                {
                    var key = new JobKey(name, "internal");
                    options.AddJob<InternalJobWrapper<T>>(j => j.WithIdentity(key));
                    options.AddTrigger(t => t.WithIdentity(name + "-trigger", "internal").ForJob(key).StartNow()
                        .WithSimpleSchedule(schedule => schedule.WithIntervalInSeconds(seconds).RepeatForever().WithMisfireHandlingInstructionNextWithRemainingCount()));
                }
                Periodic<PresenceMonitor>("presence-monitor", 5);
                Periodic<ChatConnectionMonitor>("chat-monitor", 3);
                Periodic<NewsCollectionJob>("news-github", 300);
                Periodic<NewsCollectionJob>("news-chatgpt", 60);
                Periodic<NewsSummaryJob>("news-summary", 60);
                if (enabled) Periodic<PersistentScheduleSync>("schedule-sync", 30);
                if (enabled)
                {
                var todoKey = new JobKey("todo-reminders", "frame");
                options.AddJob<InternalJobWrapper<TodoReminderJob>>(j => j.WithIdentity(todoKey));
                options.AddTrigger(t => t.WithIdentity("todo-reminders-trigger", "frame").ForJob(todoKey).StartAt(DateTimeOffset.UtcNow.AddMinutes(1)).WithSimpleSchedule(s => s.WithIntervalInMinutes(1).RepeatForever()));
                var coupleKey = new JobKey("couple-reminders", "frame");
                options.AddJob<InternalJobWrapper<CoupleReminderJob>>(j => j.WithIdentity(coupleKey));
                options.AddTrigger(t => t.WithIdentity("couple-reminders-trigger", "frame").ForJob(coupleKey)
                    .StartAt(DateTimeOffset.UtcNow.AddMinutes(1))
                    .WithSimpleSchedule(s => s.WithIntervalInMinutes(1).RepeatForever().WithMisfireHandlingInstructionNextWithRemainingCount()));
                }
                foreach (var job in jobs)
                {
                    if (string.IsNullOrWhiteSpace(job.Name) || string.IsNullOrWhiteSpace(job.Task) || !CronExpression.IsValidExpression(job.Cron))
                        throw new InvalidOperationException("定时任务名称、处理器或 Cron 无效");
                    var key = new JobKey(job.Name, "frame");
                    options.AddJob<ScheduledTaskJob>(j => j.WithIdentity(key).UsingJobData("task", job.Task));
                    options.AddTrigger(t => t.WithIdentity(job.Name + "-trigger", "frame").ForJob(key)
                        .WithCronSchedule(job.Cron, c => c.InTimeZone(TimeZoneInfo.FindSystemTimeZoneById(job.TimeZone)).WithMisfireHandlingInstructionDoNothing()));
                }
            });
            services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);
        }
        return services;
    }

    /// <summary>
    /// 校验消息连接的必要字段及部署约束
    /// </summary>
    /// <param name="section">部署消息配置</param>
    private static void ValidateMessaging(IConfiguration section)
    {
        // SMTP由组织维护页面校验并加密保存 启动只校验服务器Webhook配置
        foreach (var endpoint in section.GetSection("Webhooks:Endpoints").Get<Dictionary<string, WebhookEndpoint>>() ?? [])
        {
            if (!Uri.TryCreate(endpoint.Value.Url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.UserInfo.Length > 0
                || string.IsNullOrWhiteSpace(endpoint.Value.Secret) || endpoint.Value.Secret.Length < 32)
                throw new InvalidOperationException("Webhook 必须配置 HTTPS URL 与至少 32 字符签名密钥");
        }
    }
}
