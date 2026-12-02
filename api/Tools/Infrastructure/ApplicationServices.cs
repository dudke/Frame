using API.Authentication.Repositories;
using API.Common.Services;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Services;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
// 基础设施 服务注册 数据库连接与请求管道
using API.Tools.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;

namespace API.Infrastructure;
/// <summary>
/// 身份认证 配置与限流注册 业务依赖由 Autofac 模块扫描
/// </summary>
public static class ApplicationServices
{
    #region 服务注册
    /// <summary>
    /// 注册业务基础与身份权限服务
    /// </summary>
    /// <param name="services">服务容器</param>
    /// <param name="configuration">应用配置</param>
    /// <param name="environment">运行环境</param>
    /// <returns>服务容器</returns>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        PrepareSigningKey(configuration, environment);
        services.AddHttpContextAccessor();
        var limits = configuration.GetSection("Framework").Get<FrameworkOptions>() ?? throw new InvalidOperationException("缺少 Framework 配置");
        limits.Validate();
        services.AddScoped(_ => configuration.GetSection("Framework").Get<FrameworkOptions>()!);
        services.AddMemoryCache();
        var rules = configuration.GetRequiredSection("Validation").Get<ValidationOptions>() ?? throw new InvalidOperationException("缺少 Validation 配置");
        rules.Validate();
        if (configuration.GetValue<int>("CodeGeneration:IdentifierMaxLength") is < 1 or > 50
            || configuration.GetValue<int>("CodeGeneration:DescriptionMaxLength") is < 1 or > 100
            || configuration.GetValue<int>("CodeGeneration:RemarkMaxLength") is < 1 or > 1000
            || configuration.GetValue<int>("Monitoring:DatabaseTimeoutSeconds") is < 1 or > 15
            || configuration.GetValue<int>("Monitoring:CpuSampleMilliseconds") is < 100 or > 2000)
            throw new InvalidOperationException("代码生成长度或监控采样配置超出允许范围");
        services.AddScoped(_ => configuration.GetSection("Validation").Get<ValidationOptions>()!);
        var requestOverhead = configuration.GetValue<long>("Security:MultipartOverheadBytes");
        var clockSkew = configuration.GetValue<int>("Jwt:ClockSkewSeconds");
        if (requestOverhead <= 0 || clockSkew < 0 || clockSkew > 300)
            throw new InvalidOperationException("上传请求余量必须大于零 JWT 时钟容差必须在零至三百秒之间");
        var authWindow = configuration.GetValue<int>("Security:AuthWindowSeconds");
        var authQueue = configuration.GetValue<int>("Security:AuthQueueLimit");
        if (authWindow <= 0 || authQueue < 0) throw new InvalidOperationException("认证限流窗口必须大于零 队列长度不能为负数");
        services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options => options.MultipartBodyLengthLimit = checked(limits.MaxUploadBytes + requestOverhead));
        services.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(options => options.Limits.MaxRequestBodySize = checked(limits.MaxUploadBytes + requestOverhead));
        services.AddCors(options => options.AddPolicy("admin", policy =>
        {
            var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
            if (origins.Length > 0) policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().WithExposedHeaders("Content-Disposition", "Content-Language", "X-Runtime-Version", "X-Runtime-Organization", "X-Security-Policy-Version");
        }));
        // Service Repository 和验证器统一由 ApiAutofacModule 注册 此处仅保留框架集成
        // Identity 负责密码摘要 强度 账号规范化 安全标识和登录锁定 数据存储使用 SqlSugar
        services.AddIdentityCore<User>(options =>
        {
            options.Password.RequiredLength = limits.PasswordMinLength;
            options.Password.RequireDigit = configuration.GetValue<bool>("Identity:RequireDigit");
            options.Password.RequireUppercase = configuration.GetValue<bool>("Identity:RequireUppercase");
            options.Password.RequireLowercase = configuration.GetValue<bool>("Identity:RequireLowercase");
            options.Password.RequireNonAlphanumeric = configuration.GetValue<bool>("Identity:RequireNonAlphanumeric");
            options.Lockout.MaxFailedAccessAttempts = limits.LockoutAttempts;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(limits.LockoutMinutes);
            options.User.AllowedUserNameCharacters = rules.AllowedUserNameCharacters;
        }).AddUserStore<IdentityStore>().AddDefaultTokenProviders();
        // Identity 每个请求独立读取策略 不修改 IOptionsMonitor 中的启动选项
        services.AddScoped<Microsoft.Extensions.Options.IOptions<IdentityOptions>>(provider =>
            new Microsoft.Extensions.Options.OptionsWrapper<IdentityOptions>(SecurityPolicyService.CreateIdentityOptions(
                provider.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<IdentityOptions>>().CurrentValue,
                provider.GetRequiredService<IHttpContextAccessor>().HttpContext?.Items[SecurityPolicyService.ItemKey] as SecurityPolicy)));
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = configuration["Jwt:Issuer"],
                ValidateAudience = true, ValidAudience = configuration["Jwt:Audience"],
                ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!)),
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(clockSkew)
            };
            options.Events = new JwtBearerEvents
            {
                // 浏览器 WebSocket 无法自定义 Authorization 仅允许精确的通知与聊天 Hub 路径使用查询令牌
                OnMessageReceived = context =>
                {
                    if ((context.Request.Path == "/hubs/notifications" || context.Request.Path == "/hubs/chat") &&
                        context.Request.Query.TryGetValue("access_token", out var token)) context.Token = token;
                    return Task.CompletedTask;
                },
                OnTokenValidated = async context =>
                {
                    var provider = context.HttpContext.RequestServices;
                    if (!long.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                        || !long.TryParse(context.Principal?.FindFirstValue("sid"), out var sessionId)
                        || !long.TryParse(context.Principal?.FindFirstValue("org"), out var orgId)) { context.Fail("无效会话"); return; }
                    var identity = provider.GetRequiredService<IdentityRepository>();
                    var session = await identity.ValidateSessionAsync(userId, sessionId, orgId, context.Principal!.FindFirstValue("stamp") ?? "",
                        includeAccount: context.Request.Path == "/api/auth/me");
                    if (session is null) { context.Fail("会话失效"); return; }
                    if (session.Account is { } account) context.HttpContext.Items["ValidatedAccount"] = account;
                    SecurityPolicyService.UseValidatedSnapshot(context.HttpContext, session.Policy);
                    if (orgId == 0) provider.GetRequiredService<OrganizationContext>().EstablishAccount(session.IsAdministrator);
                    else provider.GetRequiredService<OrganizationContext>().Establish(orgId, session.IsAdministrator, session.DatabaseName);
                }
            };
        });
        services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = (int)HttpStatusCode.TooManyRequests;
            options.AddPolicy("account-chat", context => RateLimitPartition.GetFixedWindowLimiter(context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous", _ => new FixedWindowRateLimiterOptions { PermitLimit = 600, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.AddPolicy("chat-call-page", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ =>
                new FixedWindowRateLimiterOptions { PermitLimit = configuration.GetValue<int>("Security:AuthRequestsPerMinute"), Window = TimeSpan.FromSeconds(authWindow), QueueLimit = authQueue }));
        });
        return services;
    }
    /// <summary>
    /// 本机模式自动持久化随机签名密钥 对外部署要求显式配置
    /// </summary>
    /// <param name="configuration">认证配置</param>
    /// <param name="environment">运行环境</param>
    private static void PrepareSigningKey(IConfiguration configuration, IWebHostEnvironment environment)
    {
        if (string.IsNullOrWhiteSpace(configuration["Jwt:Issuer"]) || string.IsNullOrWhiteSpace(configuration["Jwt:Audience"]))
            throw new InvalidOperationException("必须配置 Jwt Issuer 与 Audience");
        if (configuration.GetValue<int>("Jwt:AccessMinutes") is < 1 or > 60 || configuration.GetValue<int>("Jwt:RefreshDays") is < 1 or > 90
            || configuration.GetValue<int>("Security:AuthRequestsPerMinute") is < 1 or > 1000) throw new InvalidOperationException("认证时效与限流配置超出允许范围");
        if (configuration.GetValue<bool>("Security:UseLocalSecrets"))
        {
            var urls = configuration["Urls"] ?? "";
            if (urls.Split(';', StringSplitOptions.RemoveEmptyEntries).Any(x => !Uri.TryCreate(x, UriKind.Absolute, out var uri) || !uri.IsLoopback))
                throw new InvalidOperationException("本机密钥模式只能监听回环地址 对外部署请禁用 Security UseLocalSecrets 并配置签名密钥");
        }
        var key = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(key))
        {
            if (!configuration.GetValue<bool>("Security:UseLocalSecrets")) throw new InvalidOperationException("请配置 Jwt SigningKey 长度至少三十二字节");
            var directory = Path.Combine(environment.ContentRootPath, ".secrets");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "jwt.key");
            // CreateNew 避免多实例同时生成不同密钥 已存在时直接复用
            try
            {
                using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                using var writer = new StreamWriter(stream);
                writer.Write(Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
            }
            catch (IOException) when (File.Exists(path)) { }
            key = File.ReadAllText(path).Trim();
            configuration["Jwt:SigningKey"] = key;
        }
        if (Encoding.UTF8.GetByteCount(key) < 32) throw new InvalidOperationException("Jwt SigningKey 长度至少三十二字节");
    }
    #endregion
}
