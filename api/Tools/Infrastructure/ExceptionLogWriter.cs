using API.Authentication.Services;
using API.Common.Services;
using API.Domains.Logs.Entities;

namespace API.Infrastructure;

/// <summary>
/// 独立主库连接记录异常索引 失败只写程序日志 避免影响原异常响应
/// </summary>
/// <param name="factory">数据库连接工厂</param>
/// <param name="logger">结构化日志记录器</param>
public sealed class ExceptionLogWriter(DatabaseFactory factory, ILogger<ExceptionLogWriter> logger)
{
    /// <summary>
    /// 写入脱敏异常索引 写入失败只记日志 避免覆盖原始请求异常
    /// </summary>
    /// <param name="context">当前请求或任务执行上下文</param>
    /// <param name="exception">需要记录的异常</param>
    /// <param name="traceId">请求链路标识</param>
    /// <param name="statusCode">响应 HTTP 状态码</param>
    /// <returns>异步操作完成任务</returns>
    public async Task WriteAsync(HttpContext context, Exception exception, string traceId, int statusCode)
    {
        try
        {
            using var db = factory.Create(factory.CatalogName);
            var type = exception.GetType().FullName ?? exception.GetType().Name;
            await db.Insertable(new ExceptionLog
            {
                OrganizationId = context.RequestServices.GetRequiredService<OrganizationContext>().Id,
                CreatedByUserId = CurrentUser.ActorId(context), TraceId = traceId,
                UserName = (context.User.Identity?.Name ?? "")[..Math.Min(100, (context.User.Identity?.Name ?? "").Length)],
                ClientIp = RequestClient.Ip(context), HttpMethod = context.Request.Method,
                Path = context.Request.Path.Value ?? "", StatusCode = statusCode,
                ElapsedMilliseconds = context.Items["RequestStopwatch"] is System.Diagnostics.Stopwatch watch ? watch.ElapsedMilliseconds : null,
                ExceptionType = type[..Math.Min(300, type.Length)]
            }).ExecuteCommandAsync();
        }
        catch (Exception writeError) { logger.LogError(writeError, "异常索引保存失败 TraceId={TraceId}", traceId); }
    }
}
