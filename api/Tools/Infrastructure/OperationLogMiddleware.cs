using API.Common.Services;
using API.Tools.Common;
using API.Domains.Logs.Entities;
// 基础设施 服务注册 数据库连接与请求管道
using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace API.Infrastructure;
/// <summary>
/// 自动记录控制器的查询及写操作 日志写入失败不改变业务响应
/// </summary>
/// <param name="next">后续请求处理管道</param>
/// <param name="logger">操作日志写入失败时使用的程序日志</param>
/// <param name="writer">有界批量日志队列</param>
public sealed class OperationLogMiddleware(RequestDelegate next, ILogger<OperationLogMiddleware> logger, OperationLogWriter writer)
{
    #region 操作记录
    /// <summary>
    /// 执行业务请求后将操作结果保存到数据库
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <returns>请求处理及日志写入任务</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        var method = context.Request.Method;
        if (action is null) { await next(context); return; }

        // 在业务请求执行前保存路由信息 避免异常处理改变当前终结点
        var startedAt = DateTime.UtcNow;
        var watch = Stopwatch.StartNew();
        context.Items["RequestStopwatch"] = watch;
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        int? failureStatus = null;
        var requestBody = context.Request.Body;
        var responseBody = context.Response.Body;
        var received = new TrafficCountingStream(requestBody);
        var sent = new TrafficCountingStream(responseBody);
        context.Request.Body = received;
        context.Response.Body = sent;
        try { await next(context); }
        catch (Exception error)
        {
            failureStatus = error switch { BusinessException business => business.StatusCode, FluentValidation.ValidationException => 400, OperationCanceledException when context.RequestAborted.IsCancellationRequested => 499, _ => 500 };
            throw;
        }
        finally
        {
            context.Request.Body = requestBody;
            context.Response.Body = responseBody;
            watch.Stop();
            await RecordAsync(context, action, method, startedAt, watch.ElapsedMilliseconds, traceId, failureStatus, received.ReadBytes, sent.WrittenBytes);
        }
    }
    /// <summary>
    /// 复用操作日志保存成功和失败请求耗时 不影响业务异常传播
    /// </summary>
    /// <param name="context">请求上下文</param>
    /// <param name="action">接口描述</param>
    /// <param name="method">请求方法</param>
    /// <param name="startedAt">开始时间</param>
    /// <param name="elapsed">耗时毫秒</param>
    /// <param name="traceId">链路标识</param>
    /// <param name="failureStatus">未处理异常对应状态</param>
    /// <param name="receivedBytes">实际读取的正文流量</param>
    /// <param name="sentBytes">实际写出的正文流量</param>
    /// <returns>日志保存任务</returns>
    private async Task RecordAsync(HttpContext context, ControllerActionDescriptor action,
        string method, DateTime startedAt, long elapsed, string traceId, int? failureStatus, long receivedBytes, long sentBytes)
    {
        var threshold = Math.Clamp(context.RequestServices.GetRequiredService<IConfiguration>().GetValue("Monitoring:SlowRequestMilliseconds", 1000), 100, 60000);
        if (elapsed >= threshold && context.Request.Path != "/api/dashboard/alerts")
            logger.LogWarning("慢接口 {Method} {Path} 耗时 {ElapsedMilliseconds}ms TraceId={TraceId}", method, context.Request.Path.Value, elapsed, traceId);
        try
        {
            var requestOrganization = context.RequestServices.GetRequiredService<OrganizationContext>();
            var personal = context.Request.Path.StartsWithSegments("/api/games") || context.Request.Path.StartsWithSegments("/api/personal") || context.Request.Path.StartsWithSegments("/api/auth") || requestOrganization.Id == null;
            var org = personal ? null : requestOrganization.Id;
            var database = personal ? context.RequestServices.GetRequiredService<DatabaseFactory>().CatalogName : requestOrganization.DatabaseName;
            if (string.IsNullOrEmpty(database)) return;
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.User.FindFirstValue("sub") ?? context.Items["AuditUserId"]?.ToString();
            var userName = context.User.Identity?.Name ?? context.Items["AuditUserName"]?.ToString() ?? "anonymous";
            await writer.EnqueueAsync(database, new OperationLog
            {
                OrganizationId = org,
                ClientType = ClientTypes.From(context),
                ReceivedBytes = receivedBytes,
                SentBytes = sentBytes,
                CreatedAt = startedAt,
                Module = action.ControllerName,
                Action = action.ActionName,
                UserId = long.TryParse(userId, out var actorId) && actorId > 0 ? actorId : null,
                UserName = userName[..Math.Min(userName.Length, 200)],
                HttpMethod = method,
                RequestPath = context.Request.Path.Value ?? string.Empty,
                ClientIp = RequestClient.Ip(context),
                TraceId = traceId,
                StatusCode = failureStatus ?? context.Response.StatusCode,
                IsSuccess = failureStatus is null && context.Response.StatusCode is >= 200 and < 300,
                ElapsedMilliseconds = elapsed
            }, elapsed >= threshold);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "操作日志保存失败，TraceId={TraceId}", traceId);
        }
    }
    #endregion
}
