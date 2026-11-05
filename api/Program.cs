using Microsoft.AspNetCore.RateLimiting;
using API.Common.Services;
using API.Domains.Configuration.Services;
using API.Domains.OrganizationManagement.Services;

using API.Infrastructure;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Events;
using System.Diagnostics;
using System.Text;
using API.Tools.Common;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.ResponseCompression;
using System.IO.Compression;

namespace API;
/// <summary>
/// 后台应用启动入口 负责注册服务 同步数据库和组装请求管道
/// </summary>
internal static class Program
{
    #region 应用启动
    /// <summary>
    /// 启动后台应用 或仅按业务实体同步数据库
    /// </summary>
    /// <param name="args">命令行参数 包含环境 监听地址和迁移开关</param>
    /// <returns>应用结束或结构同步完成后的任务</returns>
    private static async Task Main(string[] args)
    {
        // 使用统一字符编码 避免终端将中文日志按其他编码解析
        Console.OutputEncoding = new UTF8Encoding(false);
        var schemaPlan = args.Contains("--schema-plan", StringComparer.OrdinalIgnoreCase);
        var migrationOnly = args.Contains("--migrate", StringComparer.OrdinalIgnoreCase);
        var personalCommands = args.Where(x => x.StartsWith("--personal-data-", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (personalCommands.Length > 1 || personalCommands.Any(x => x is not ("--personal-data-plan" or "--personal-data-migrate" or "--personal-data-verify" or "--personal-data-restore"))
            || personalCommands.Length > 0 && (migrationOnly || schemaPlan)) throw new ArgumentException("个人数据维护命令不能混用");
        #region 日志引导
        // 初始化引导日志 服务注册失败时也能输出异常
        Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();
        #endregion

        try
        {
            var startupWatch = Stopwatch.StartNew();
            // migrate 参数是应用开关 不交给键值形式的配置参数解析器
            var builder = WebApplication.CreateBuilder(args.Where(x =>
                !x.StartsWith("--personal-data-", StringComparison.OrdinalIgnoreCase) && !string.Equals(x, "--migrate", StringComparison.OrdinalIgnoreCase) && !string.Equals(x, "--schema-plan", StringComparison.OrdinalIgnoreCase)).ToArray());
            #region 服务注册
            builder.Services.Configure<RequestLocalizationOptions>(options =>
            {
                options.SetDefaultCulture("zh-CN").AddSupportedCultures("zh-CN", "en-US", "zh", "en")
                    .AddSupportedUICultures("zh-CN", "en-US", "zh", "en");
                options.RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()];
                options.ApplyCurrentCultureToResponseHeaders = true;
            });
            // Autofac 接管容器 框架服务由适配器自动导入 业务类型按约定扫描注册
            builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
            builder.Host.ConfigureContainer<ContainerBuilder>(container => container.RegisterModule(new ApiAutofacModule()));
            // 使用配置创建正式日志 引导日志负责记录服务注册前的启动错误
            builder.Services.AddSerilog((services, logger) => logger
                .ReadFrom.Configuration(FileLogConfiguration.Create(builder.Configuration, builder.Environment.ContentRootPath))
                .ReadFrom.Services(services).Enrich.FromLogContext());
            // 控制器参数校验失败时返回统一响应 并保持 HTTP 400 状态
            builder.Services.AddSingleton<API.Domains.Personal.News.NewsFeedService>();
            builder.Services.AddSingleton<API.Domains.Personal.News.NewsSummaryService>();
            builder.Services.AddControllers(options => { options.Filters.Add<PermissionFilter>(); options.Filters.Add<SubmissionGuardFilter>(); }).ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var errors = context.ModelState.Where(x => x.Value?.Errors.Count > 0)
                        .ToDictionary(x => x.Key, x => x.Value!.Errors.Select(_ =>
                            ApiMessages.Text("参数 {0} 无效", [x.Key])).ToArray());
                    return new BadRequestObjectResult(ApiResponse<object>.Create(context.HttpContext, errors, (int)HttpStatusCode.BadRequest, "参数验证失败"));
                };
            }).AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new SnowflakeJsonConverter()));
            // Swagger 从接口声明与 XML 文档注释生成请求和响应说明
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(options =>
            {
                // 雪花标识以字符串返回 Swagger 同样声明为字符串以免前端误用数字
                options.MapType<long>(() => new OpenApiSchema { Type = JsonSchemaType.String, Pattern = "^-?[0-9]+$", Description = "六十四位整数字符串 雪花标识请原样传递" });
                options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "API.xml"));
                options.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
                    Description = "填写登录返回的 accessToken 无需填写 Bearer 前缀"
                });
                options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("bearer", document)] = []
                });
            });
            // 注册统一异常处理 数据库连接和结构同步由独立服务负责
            builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
            builder.Services.AddProblemDetails();
            builder.Services.AddResponseCompression(options =>
            {
                options.EnableForHttps = true;
                options.Providers.Add<BrotliCompressionProvider>();
                options.Providers.Add<GzipCompressionProvider>();
            });
            builder.Services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);
            builder.Services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);
            builder.Services.AddDatabase(builder.Configuration);
            builder.Services.AddSingleton<DatabaseStartup>();
            builder.Services.AddHostedService(provider => provider.GetRequiredService<DatabaseStartup>());
            builder.Services.AddHealthChecks().AddCheck<DatabaseStartupHealthCheck>("database-startup", tags: ["ready"]);
            // 三层业务服务 Identity JWT 接口权限和登录限流统一注册
            builder.Services.AddApplicationServices(builder.Configuration, builder.Environment);
            builder.Services.AddFrameInfrastructure(builder.Configuration, builder.Environment);
            builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
                foreach (var proxy in builder.Configuration.GetSection("Security:KnownProxies").Get<string[]>() ?? [])
                    options.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));
            });
            #endregion

            var app = builder.Build();
            ApiMessages.Configure(app.Services.GetRequiredService<IHttpContextAccessor>());
            app.UseForwardedHeaders();
            if (personalCommands.Length == 1)
            {
                using var scope = app.Services.CreateScope();
                var maintenance = scope.ServiceProvider.GetRequiredService<API.Domains.Personal.Repositories.AccountingMigrationRepository>();
                switch (personalCommands[0])
                {
                    case "--personal-data-plan": Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(await maintenance.PlanAsync())); break;
                    case "--personal-data-verify": Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(await maintenance.VerifyAsync())); break;
                    case "--personal-data-migrate": await maintenance.MigrateAsync(); break;
                    case "--personal-data-restore": await maintenance.RestoreAsync(); break;
                }
                await app.DisposeAsync(); return;
            }
            if (schemaPlan)
            {
                using var scope = app.Services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DatabaseSchemaSynchronizer>().InspectAsync();
                await app.DisposeAsync(); return;
            }
            #region 数据库同步
            // migrate 参数仅同步数据库 不启动 HTTP 服务
            // 启动配置为 true 或手动传入 migrate 时执行相同的实体同步逻辑
            if (migrationOnly)
            {
                using var scope = app.Services.CreateScope();
                var databaseWatch = Stopwatch.StartNew();
                await scope.ServiceProvider.GetRequiredService<DatabaseSchemaSynchronizer>().SynchronizeAsync();
                Log.Information("数据库结构同步耗时 {ElapsedMs} 毫秒", databaseWatch.ElapsedMilliseconds);
                // 补齐默认权限和首个管理员 既有数据不会被重置
                databaseWatch.Restart();
                await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync();
                Log.Information("数据库基础数据初始化耗时 {ElapsedMs} 毫秒", databaseWatch.ElapsedMilliseconds);
            }
            if (migrationOnly)
            {
                await app.DisposeAsync();
                Console.WriteLine("数据库同步成功 退出码 0");
                return;
            }
            #endregion

            #region 请求管道
            // 语言先于异常处理和认证生效 仅使用语言请求头 不改变业务数据
            app.UseRequestLocalization();
            // 请求日志包裹异常处理 记录处理后的真实 HTTP 状态与耗时
            app.UseSerilogRequestLogging(options =>
            {
                // 将失败请求提升日志等级 认证拒绝等没有抛异常的请求也能进入 NG 文件
                options.GetLevel = (context, _, exception) => exception is not null || context.Response.StatusCode >= (int)HttpStatusCode.InternalServerError
                    ? LogEventLevel.Error : context.Response.StatusCode >= (int)HttpStatusCode.BadRequest ? LogEventLevel.Warning : LogEventLevel.Information;
                options.EnrichDiagnosticContext = (diagnostic, context) =>
                    diagnostic.Set("TraceId", Activity.Current?.Id ?? context.TraceIdentifier);
            });
            // 同步尚未完成时仅允许健康探针 业务管道不能访问未就绪的表结构。
            app.Use(async (context, next) =>
            {
                if (!context.Request.Path.StartsWithSegments("/health") && !app.Services.GetRequiredService<DatabaseStartup>().IsReady)
                {
                    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                    await context.Response.WriteAsJsonAsync(ApiResponse<object>.Create(context, null, 503, "服务正在初始化"));
                    return;
                }
                await next(context);
            });
            // 先匹配控制器路由 操作日志才能识别业务模块和方法
            app.UseRouting();
            // 身份资料也压缩；登录及刷新令牌响应和文件下载保持原传输方式。
            app.UseWhen(context => context.Request.Path.StartsWithSegments("/api")
                && (!context.Request.Path.StartsWithSegments("/api/auth") || HttpMethods.IsGet(context.Request.Method))
                && !context.Request.Path.StartsWithSegments("/api/files"),
                branch => branch.UseResponseCompression());
            // 仅放行明确配置的前端来源 允许登录接口及带 Authorization 的预检
            app.UseCors("admin");
            // 操作日志包裹异常处理 使失败请求也记录最终状态码
            app.UseMiddleware<OperationLogMiddleware>();
            app.UseExceptionHandler(new ExceptionHandlerOptions { SuppressDiagnosticsCallback = _ => true });
            // 为没有响应正文的错误状态补充统一 JSON 例如不存在的路由
            app.UseStatusCodePages(async context =>
            {
                var http = context.HttpContext;
                await http.Response.WriteAsJsonAsync(ApiResponse<object>.Create(http, null,
                    http.Response.StatusCode, http.Response.StatusCode switch
                    {
                        (int)HttpStatusCode.Unauthorized => "请先登录或令牌已失效", (int)HttpStatusCode.Forbidden => "没有该操作的权限",
                        (int)HttpStatusCode.NotFound => "接口不存在", (int)HttpStatusCode.MethodNotAllowed => "请求方法不支持", (int)HttpStatusCode.TooManyRequests => "请求过于频繁 请稍后重试", _ => "请求未成功"
                    }));
            });
            // 验证令牌签名 用户状态和数据库会话 身份会供后续授权及审计使用
            app.Use(RequestMetrics.InvokeAsync);
            app.UseAuthentication();
            app.Use(async (context, next) =>
            {
                if (context.Request.Path.StartsWithSegments("/api"))
                    await context.RequestServices.GetRequiredService<SecurityPolicyService>().ApplyAsync(context);
                await next(context);
            });
            app.Use(async (context, next) =>
            {
                await context.RequestServices.GetRequiredService<OrganizationAccessService>().SelectAsync(context);
                await context.RequestServices.GetRequiredService<RuntimeSettingsService>().ApplyAsync(context);
                await next(context);
            });
            // 按配置开关公开 Swagger 页面
            if (app.Configuration.GetValue<bool>("Swagger:Enabled"))
            {
                app.UseSwagger();
                app.UseSwaggerUI();
                // 服务就绪后由应用独立打开浏览器 不绑定浏览器关闭与应用生命周期
                if (app.Configuration.GetValue<bool>("Swagger:OpenOnStartup"))
                    app.Lifetime.ApplicationStarted.Register(() => OpenSwaggerInBrowser(app));
            }
            app.UseAuthorization();
            // 限流放在异常与状态码统一处理内部 拒绝请求也返回统一 JSON
            app.UseRateLimiter();
            app.MapControllers();
            app.MapHub<ChatHub>("/hubs/chat", options => options.CloseOnAuthenticationExpiration = true).RequireRateLimiting("account-chat");
            app.MapHub<NotificationHub>("/hubs/notifications", options => options.CloseOnAuthenticationExpiration = true);
            // 存活检查供进程监控 就绪检查供流量调度 不公开数据库异常细节
            app.MapHealthChecks("/health/live", new HealthCheckOptions
            {
                Predicate = _ => false,
                ResponseWriter = WriteHealthResponseAsync
            }).AllowAnonymous();
            app.MapHealthChecks("/health/ready", new HealthCheckOptions
            {
                Predicate = check => check.Tags.Contains("ready"),
                ResponseWriter = WriteHealthResponseAsync
            }).AllowAnonymous();
            app.Lifetime.ApplicationStarted.Register(() =>
                Log.Information("应用启动完成 总耗时 {ElapsedMs} 毫秒", startupWatch.ElapsedMilliseconds));
            Log.Information("应用准备启动主机 累计耗时 {ElapsedMs} 毫秒", startupWatch.ElapsedMilliseconds);
            await app.RunAsync();
            #endregion
        }
        catch (Exception exception)
        {
            Log.Fatal(exception, "应用启动或运行失败");
            Environment.ExitCode = 1;
            if (migrationOnly)
                Console.Error.WriteLine("数据库同步失败 退出码 1 请查看上方错误或本地日志");
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }
    /// <summary>
    /// 打开默认浏览器访问实际监听地址的 Swagger 浏览器关闭不影响服务运行
    /// </summary>
    /// <param name="app">已启动的后台应用</param>
    private static void OpenSwaggerInBrowser(WebApplication app)
    {
        var address = app.Urls.FirstOrDefault(url => url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            ?? app.Urls.FirstOrDefault();
        if (address is null) return;
        var url = $"{address.TrimEnd('/')}/swagger";
        try
        {
            // 只交给系统打开页面 不等待浏览器退出 释放进程句柄不会关闭浏览器
            using var browser = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            // 浏览器不可用时仍保持后端运行 可按日志中的地址手动访问
            Log.Warning(exception, "Swagger 浏览器打开失败 请手动访问 {SwaggerUrl}", url);
        }
    }
    /// <summary>
    /// 输出最小健康状态 就绪失败由健康检查中间件设置为五零三
    /// </summary>
    /// <param name="context">请求上下文</param>
    /// <param name="report">健康检查结果</param>
    /// <returns>响应写入任务</returns>
    private static Task WriteHealthResponseAsync(HttpContext context, Microsoft.Extensions.Diagnostics.HealthChecks.HealthReport report)
        => context.Response.WriteAsJsonAsync(ApiResponse<object>.Create(context, new { status = report.Status.ToString() },
            context.Response.StatusCode, context.Response.StatusCode == 200 ? "健康" : "暂不可用"), context.RequestAborted);
    #endregion
}
