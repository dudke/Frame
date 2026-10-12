// 基础设施 服务注册 数据库连接与请求管道
using FluentValidation;
using Npgsql;
using Microsoft.AspNetCore.Diagnostics;
using System.Diagnostics;
using API.Tools.Common;

namespace API.Infrastructure;
/// <summary>
/// 将未处理异常转换为统一响应 详细异常仅写入日志
/// </summary>
/// <param name="logger">异常日志记录器</param>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, ExceptionLogWriter exceptionLogs) : IExceptionHandler
{
    #region 异常处理
    /// <summary>
    /// 处理服务端异常
    /// </summary>
    /// <param name="httpContext">请求上下文</param>
    /// <param name="exception">捕获的异常</param>
    /// <param name="cancellationToken">请求取消标识</param>
    /// <returns>是否已处理异常</returns>
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        var statusCode = exception switch
        {
            BusinessException business => business.StatusCode,
            ValidationException => 400,
            BadHttpRequestException request => request.StatusCode,
            PostgresException { SqlState: "23505" } => 409,
            _ => 500
        };
        if (statusCode >= 500)
        {
            logger.LogError(exception, "请求处理失败，TraceId={TraceId}", traceId);
            await exceptionLogs.WriteAsync(httpContext, exception, traceId, statusCode);
        }
        else
            logger.LogWarning("请求格式错误，StatusCode={StatusCode} TraceId={TraceId}", statusCode, traceId);
        httpContext.Response.StatusCode = statusCode;
        var errors = exception is ValidationException validation
            ? validation.Errors.GroupBy(x => x.PropertyName).ToDictionary(x => x.Key, x => x.Select(e => e.ErrorMessage).ToArray()) : null;
        var message = exception switch
        {
            BusinessException business => business.Message,
            ValidationException => "参数验证失败",
            PostgresException { SqlState: "23505" } => "账号或编码已存在 软删除后编码仍保留",
            _ => statusCode >= 500 ? "服务器内部错误" : "请求格式错误"
        };
        await httpContext.Response.WriteAsJsonAsync(ApiResponse<object>.Create(httpContext, errors, statusCode, message), cancellationToken);
        return true;
    }
    #endregion
}
