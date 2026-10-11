// 基础设施 服务注册 数据库连接与请求管道
using API.Dtos;
using API.Common;
using API.Entities;
using API.Repositories;
using API.Services;
using FluentValidation;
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
/// 身份认证 三层服务 验证器与限流的集中注册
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
        services.AddSingleton(limits);
        services.AddScoped<OrganizationContext>();
        services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options => options.MultipartBodyLengthLimit = limits.MaxUploadBytes + 1048576);
        services.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(options => options.Limits.MaxRequestBodySize = limits.MaxUploadBytes + 1048576);
        services.AddCors(options => options.AddPolicy("admin", policy =>
        {
            var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
            if (origins.Length > 0) policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().WithExposedHeaders("Content-Disposition");
        }));
        services.AddScoped(typeof(IRepository<>), typeof(BaseRepository<>));
        services.AddScoped<DatabaseUnitOfWork>();
        services.AddScoped<DorpRepository>();
        services.AddScoped<DorpService>();
        services.AddScoped<DashboardRepository>();
        services.AddScoped<DashboardService>();
        services.AddScoped<SystemMonitorService>();
        services.AddScoped<IdentityRepository>();
        services.AddScoped<AuthorizationRepository>();
        services.AddScoped<CurrentUser>();
        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();
        services.AddScoped<AuthorizationService>();
        services.AddScoped<LogService>();
        services.AddScoped<AuditService>();
        services.AddScoped<DatabaseSeeder>();
        services.AddScoped<OrganizationRepository>();
        services.AddScoped<OrganizationProvisioningService>();
        services.AddScoped<OrganizationService>();
        services.AddScoped<PermissionFilter>();
        services.AddScoped<CodeGeneratorRepository>();
        services.AddScoped<CodeGeneratorService>();
        // 生成模块按实体标记自动注册 仓储与业务文件无需修改公共注册代码
        foreach (var dto in typeof(BaseDto).Assembly.GetTypes().Where(type => Attribute.IsDefined(type, typeof(GeneratedEntityAttribute))))
        {
            var prefix = dto.Name[..^3];
            var assembly = dto.Assembly;
            var validator = assembly.GetType("API.Services." + prefix + "Validator")!;
            services.AddScoped(typeof(IValidator<>).MakeGenericType(dto), validator);
            foreach (var name in new[] { "API.Services." + prefix + "Service", "API.Repositories." + prefix + "Repository" })
                if (assembly.GetType(name) is Type implementation) services.AddScoped(implementation);
        }
        services.AddScoped(typeof(ManagementService<,>));
        services.AddScoped<IValidator<LoginDto>, LoginValidator>();
        services.AddScoped<IValidator<RefreshDto>, RefreshValidator>();
        services.AddScoped<IValidator<UserDto>, UserValidator>();
        services.AddScoped<IValidator<RoleDto>, RoleValidator>();
        services.AddScoped<IValidator<MenuDto>, MenuValidator>();
        services.AddScoped<IValidator<OrganizationDto>, OrganizationValidator>();
        services.AddScoped<IValidator<PositionDto>, PositionValidator>();
        // Identity 负责密码摘要 强度 账号规范化 安全标识和登录锁定 数据存储使用 SqlSugar
        services.AddIdentityCore<User>(options =>
        {
            options.Password.RequiredLength = limits.PasswordMinLength;
            options.Password.RequireDigit = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Lockout.MaxFailedAccessAttempts = limits.LockoutAttempts;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(limits.LockoutMinutes);
            options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@";
        }).AddUserStore<IdentityStore>().AddDefaultTokenProviders();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = configuration["Jwt:Issuer"],
                ValidateAudience = true, ValidAudience = configuration["Jwt:Audience"],
                ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!)),
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(10)
            };
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var provider = context.HttpContext.RequestServices;
                    if (!long.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                        || !long.TryParse(context.Principal?.FindFirstValue("sid"), out var sessionId)) { context.Fail("无效会话"); return; }
                    var identity = provider.GetRequiredService<IdentityRepository>();
                    var user = await identity.AccountAsync(userId);
                    var session = await identity.SessionAsync(sessionId);
                    if (user is null || !user.Enabled || user.SecurityStamp != context.Principal!.FindFirstValue("stamp")
                        || session is null || session.UserId != userId || session.ExpiresAt <= DateTime.UtcNow)
                        { context.Fail("会话失效"); return; }
                    if (!long.TryParse(context.Principal.FindFirstValue("org"), out var orgId) || session.OrganizationId != orgId || !await identity.CanLoginAsync(user, orgId))
                    { context.Fail("组织不可用"); return; }
                    var selected = await identity.OrganizationAsync(orgId);
                    if (selected is null) { context.Fail("组织未初始化"); return; }
                    provider.GetRequiredService<OrganizationContext>().Establish(orgId, user.IsAdministrator, selected.DatabaseName);
                }
            };
        });
        services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = 429;
            options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ =>
                new FixedWindowRateLimiterOptions { PermitLimit = configuration.GetValue<int>("Security:AuthRequestsPerMinute"), Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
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
