using API.Common;
using Microsoft.AspNetCore.Diagnostics;
using System.Diagnostics;

namespace API.Infrastructure;
/// <summary>
/// 将未处理异常转换为统一响应 详细异常仅写入日志
/// </summary>
/// <param name="logger">异常日志记录器</param>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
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
        var statusCode = exception is BadHttpRequestException badRequest
            ? badRequest.StatusCode : StatusCodes.Status500InternalServerError;
        if (statusCode >= 500)
            logger.LogError(exception, "请求处理失败，TraceId={TraceId}", traceId);
        else
            logger.LogWarning("请求格式错误，StatusCode={StatusCode} TraceId={TraceId}", statusCode, traceId);
        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(
            ApiResponse<object>.Create(httpContext, null, statusCode,
                statusCode >= 500 ? "服务器内部错误" : "请求格式错误"), cancellationToken);
        return true;
    }
    #endregion
}
