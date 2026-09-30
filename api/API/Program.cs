using API.Common;
using API.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using System.Diagnostics;
using System.Text;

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
        var migrationOnly = args.Contains("--migrate", StringComparer.OrdinalIgnoreCase);
        #region 日志引导
        // 初始化引导日志 服务注册失败时也能输出异常
        Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();
        #endregion

        try
        {
            // migrate 参数是应用开关 不交给键值形式的配置参数解析器
            var builder = WebApplication.CreateBuilder(args.Where(x =>
                !string.Equals(x, "--migrate", StringComparison.OrdinalIgnoreCase)).ToArray());
            #region 服务注册
            // 使用配置创建正式日志 引导日志负责记录服务注册前的启动错误
            builder.Services.AddSerilog((services, logger) => logger
                .ReadFrom.Configuration(builder.Configuration)
                .ReadFrom.Services(services).Enrich.FromLogContext());
            // 控制器参数校验失败时返回统一响应 并保持 HTTP 400 状态
            builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var errors = context.ModelState.Where(x => x.Value?.Errors.Count > 0)
                        .ToDictionary(x => x.Key, x => x.Value!.Errors.Select(e =>
                            string.IsNullOrEmpty(e.ErrorMessage) ? "参数格式无效" : e.ErrorMessage).ToArray());
                    return new BadRequestObjectResult(ApiResponse<object>.Create(context.HttpContext, errors, 400, "参数验证失败"));
                };
            });
            // Swagger 从接口声明与 XML 文档注释生成请求和响应说明
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(options =>
                options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "API.xml")));
            // 注册统一异常处理 数据库连接和结构同步由独立服务负责
            builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
            builder.Services.AddProblemDetails();
            builder.Services.AddDatabase(builder.Configuration);
            #endregion

            var app = builder.Build();
            #region 数据库同步
            // migrate 参数仅同步数据库 不启动 HTTP 服务
            // 启动配置为 true 或手动传入 migrate 时执行相同的实体同步逻辑
            if (migrationOnly || builder.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
            {
                using var scope = app.Services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DatabaseSchemaSynchronizer>().SynchronizeAsync();
            }
            if (migrationOnly)
            {
                await app.DisposeAsync();
                Console.WriteLine("数据库同步成功 退出码 0");
                return;
            }
            #endregion

            #region 请求管道
            // 请求日志包裹异常处理 记录处理后的真实 HTTP 状态与耗时
            app.UseSerilogRequestLogging(options => options.EnrichDiagnosticContext = (diagnostic, context) =>
                diagnostic.Set("TraceId", Activity.Current?.Id ?? context.TraceIdentifier));
            // 先匹配控制器路由 操作日志才能识别业务模块和方法
            app.UseRouting();
            // 操作日志包裹异常处理 使失败请求也记录最终状态码
            app.UseMiddleware<OperationLogMiddleware>();
            app.UseExceptionHandler(new ExceptionHandlerOptions { SuppressDiagnosticsCallback = _ => true });
            // 为没有响应正文的错误状态补充统一 JSON 例如不存在的路由
            app.UseStatusCodePages(async context =>
            {
                var http = context.HttpContext;
                await http.Response.WriteAsJsonAsync(ApiResponse<object>.Create(http, null,
                    http.Response.StatusCode, "请求未成功"));
            });
            // 仅开发环境公开 Swagger 页面 正式环境仍保留业务接口
            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }
            app.UseAuthorization();
            app.MapControllers();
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
    #endregion
}
