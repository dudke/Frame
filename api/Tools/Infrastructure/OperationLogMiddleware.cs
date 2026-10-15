// 基础设施 服务注册 数据库连接与请求管道
using System.Diagnostics;
using System.Security.Claims;
using API.Entities;
using Microsoft.AspNetCore.Mvc.Controllers;
using API.Services;
using API.Repositories;

namespace API.Infrastructure;
/// <summary>
/// 自动记录控制器的查询及写操作 日志写入失败不改变业务响应
/// </summary>
/// <param name="next">后续请求处理管道</param>
/// <param name="logger">操作日志写入失败时使用的程序日志</param>
public sealed class OperationLogMiddleware(RequestDelegate next, ILogger<OperationLogMiddleware> logger)
{
    #region 操作记录
    /// <summary>
    /// 执行业务请求后将操作结果保存到数据库
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <param name="scopeFactory">独立日志数据库作用域工厂</param>
    /// <returns>请求处理及日志写入任务</returns>
    public async Task InvokeAsync(HttpContext context, IServiceScopeFactory scopeFactory)
    {
        var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        var method = context.Request.Method;
        if (action is null) { await next(context); return; }
        var auditRequired = HttpMethods.IsGet(method) || HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method)
            || HttpMethods.IsDelete(method) || action.ActionName == "Export";

        // 在业务请求执行前保存路由信息 避免异常处理改变当前终结点
        var startedAt = DateTime.UtcNow;
        var watch = Stopwatch.StartNew();
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        await next(context);
        watch.Stop();
        try
        {
            // 使用独立客户端 防止业务事务失败影响操作日志持久化
            using var scope = scopeFactory.CreateScope();
            var requestOrganization = context.RequestServices.GetRequiredService<OrganizationContext>();
            if (requestOrganization.Id is not long org) return;
            scope.ServiceProvider.GetRequiredService<OrganizationContext>().Establish(org, requestOrganization.IsAdministrator, requestOrganization.DatabaseName!);
            await scope.ServiceProvider.GetRequiredService<DashboardRepository>().RecordAsync(org, context.Response.StatusCode >= (int)HttpStatusCode.BadRequest);
            if (!auditRequired) return;
            var audit = scope.ServiceProvider.GetRequiredService<AuditService>();
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.User.FindFirstValue("sub") ?? context.Items["AuditUserId"]?.ToString();
            var userName = context.User.Identity?.Name ?? context.Items["AuditUserName"]?.ToString() ?? "anonymous";
            await audit.WriteAsync(new OperationLog
            {
                OrganizationId = org,
                CreatedAt = startedAt,
                Module = action.ControllerName,
                Action = action.ActionName,
                UserId = long.TryParse(userId, out var actorId) && actorId > 0 ? actorId : null,
                UserName = userName[..Math.Min(userName.Length, 200)],
                HttpMethod = method,
                RequestPath = context.Request.Path.Value ?? string.Empty,
                ClientIp = RequestClient.Ip(context),
                TraceId = traceId,
                StatusCode = context.Response.StatusCode,
                IsSuccess = context.Response.StatusCode is >= 200 and < 300,
                ElapsedMilliseconds = watch.ElapsedMilliseconds
            });
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "操作日志保存失败，TraceId={TraceId}", traceId);
        }
    }
    #endregion
}
