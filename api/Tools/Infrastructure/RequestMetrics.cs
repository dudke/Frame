using System.Diagnostics;
using System.Globalization;

namespace API.Infrastructure;

/// <summary>
/// 显式开启的开发环境请求指标 不记录 SQL 参数或认证内容
/// </summary>
public sealed class RequestMetrics
{
    /// <summary>
    /// 请求内指标存储键
    /// </summary>
    public const string ItemKey = "Frame.RequestMetrics";
    /// <summary>
    /// 当前请求已执行的数据库命令次数
    /// </summary>
    private int queries;
    /// <summary>
    /// 记录一次 ORM 命令
    /// </summary>
    public void RecordQuery() => Interlocked.Increment(ref queries);
    /// <summary>
    /// 包裹完整请求并在响应开始前写入耗时与命令数量
    /// </summary>
    /// <param name="http">当前请求</param>
    /// <param name="next">后续请求管道</param>
    /// <returns>请求完成任务</returns>
    public static async Task InvokeAsync(HttpContext http, RequestDelegate next)
    {
        var metrics = new RequestMetrics();
        var started = Stopwatch.GetTimestamp();
        http.Items[ItemKey] = metrics;
        http.Response.OnStarting(() =>
        {
            http.Response.Headers["X-Database-Commands"] = metrics.queries.ToString(CultureInfo.InvariantCulture);
            http.Response.Headers["Server-Timing"] = "app;dur=" + Stopwatch.GetElapsedTime(started).TotalMilliseconds.ToString("F2", CultureInfo.InvariantCulture);
            return Task.CompletedTask;
        });
        await next(http);
    }
}
