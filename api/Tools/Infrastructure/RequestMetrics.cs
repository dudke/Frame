using System.Diagnostics;
using System.Globalization;

namespace API.Infrastructure;

/// <summary>
/// 请求处理耗时与数据库命令计数 不记录 SQL 参数或认证内容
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
    /// 记录到响应头发出前的应用耗时 与浏览器总耗时对照区分网络及代理开销
    /// </summary>
    /// <param name="http">当前请求</param>
    /// <param name="next">后续请求管道</param>
    /// <returns>请求完成任务</returns>
    public static async Task InvokeAsync(HttpContext http, RequestDelegate next)
    {
        var api = http.Request.Path.StartsWithSegments("/api");
        var negotiation = http.Request.Path.StartsWithSegments("/hubs")
            && http.Request.Path.Value?.EndsWith("/negotiate", StringComparison.Ordinal) == true;
        // WebSocket 的存活时长不是单次接口处理耗时
        if (!api && !negotiation) { await next(http); return; }
        var metrics = new RequestMetrics();
        var started = Stopwatch.GetTimestamp();
        http.Items[ItemKey] = metrics;
        http.Response.OnStarting(() =>
        {
            if (http.User.Identity?.IsAuthenticated == true && !http.Request.Path.StartsWithSegments("/api/auth"))
                http.Response.Headers["X-Database-Commands"] = metrics.queries.ToString(CultureInfo.InvariantCulture);
            http.Response.Headers["Server-Timing"] = "app;dur=" + Stopwatch.GetElapsedTime(started).TotalMilliseconds.ToString("F2", CultureInfo.InvariantCulture);
            return Task.CompletedTask;
        });
        await next(http);
    }
}
