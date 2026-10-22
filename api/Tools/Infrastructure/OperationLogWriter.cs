using API.Domains.Logs.Entities;
using API.Domains.Dashboard.Entities;
using SqlSugar;
using System.Threading.Channels;

namespace API.Infrastructure;

/// <summary>
/// 有界队列批量保存访问日志和日计数 不把数据库写入放在响应链路
/// </summary>
/// <param name="factory">数据库连接工厂</param>
/// <param name="logger">后台保存异常</param>
public sealed class OperationLogWriter(DatabaseFactory factory, ILogger<OperationLogWriter> logger) : BackgroundService
{
    /// <summary>
    /// 有界日志写入队列 防止待写入日志无限占用内存
    /// </summary>
    private readonly Channel<Entry> pending = Channel.CreateBounded<Entry>(new BoundedChannelOptions(2048)
        { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
    /// <summary>
    /// 只累计访问指标而不保留明细的高频监控路径
    /// </summary>
    private static readonly HashSet<string> RoutineReads = ["/api/dashboard/presence", "/api/dashboard/system",
        "/api/dashboard/alerts", "/api/dashboard/infrastructure", "/api/notifications", "/api/notifications/unread-count",
        "/api/auth/settings", "/api/system/appearance"];

    /// <summary>
    /// 入队脱离请求作用域的最小记录 队列满时施加背压而不静默丢弃
    /// </summary>
    /// <param name="database">已验证的组织数据库</param>
    /// <param name="log">脱敏操作元数据</param>
    /// <param name="slow">是否达到慢请求阈值</param>
    /// <returns>入队完成任务</returns>
    public ValueTask EnqueueAsync(string database, OperationLog log, bool slow)
    {
        log.CreatedByUserId = log.UserId;
        var retain = log.HttpMethod != "GET" || !RoutineReads.Contains(log.RequestPath) || log.StatusCode >= 400 || slow;
        return pending.Writer.WriteAsync(new(database, log, retain));
    }

    /// <summary>
    /// 按数据库批量写日志 并按组织日期合并请求计数
    /// </summary>
    /// <param name="stoppingToken">主机停止信号</param>
    /// <returns>后台处理任务</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<Entry>(128);
        // 退出由队列完成驱动 让正常停机时已接受的记录有机会排空
        while (await pending.Reader.WaitToReadAsync())
        {
            await Task.Delay(15);
            batch.Clear();
            while (batch.Count < 128 && pending.Reader.TryRead(out var entry)) batch.Add(entry);
            foreach (var group in batch.GroupBy(x => x.Database))
            {
                using var db = factory.Create(group.Key);
                try
                {
                    await db.Ado.BeginTranAsync();
                    var logs = group.Where(x => x.Retain).Select(x => x.Log).ToArray();
                    if (logs.Length > 0) await db.Insertable(logs).ExecuteCommandAsync();
                    foreach (var daily in group.GroupBy(x => new { x.Log.OrganizationId, Day = x.Log.CreatedAt.Date })
                        .OrderBy(x => x.Key.OrganizationId).ThenBy(x => x.Key.Day))
                    {
                        await DatabaseFactory.LockTransactionAsync(db, $"request-count:{daily.Key.OrganizationId}:{daily.Key.Day:yyyyMMdd}");
                        var count = daily.Count();
                        var failures = daily.Count(x => x.Log.StatusCode >= 400);
                        var webRequests = daily.LongCount(entry => entry.Log.ClientType == ClientTypes.Web);
                        var webFailures = daily.LongCount(entry => entry.Log.ClientType == ClientTypes.Web && entry.Log.StatusCode >= 400);
                        var webReceivedBytes = daily.Where(entry => entry.Log.ClientType == ClientTypes.Web).Sum(entry => entry.Log.ReceivedBytes);
                        var webSentBytes = daily.Where(entry => entry.Log.ClientType == ClientTypes.Web).Sum(entry => entry.Log.SentBytes);
                        var miniProgramRequests = daily.LongCount(entry => entry.Log.ClientType == ClientTypes.MiniProgram);
                        var miniProgramFailures = daily.LongCount(entry => entry.Log.ClientType == ClientTypes.MiniProgram && entry.Log.StatusCode >= 400);
                        var miniProgramReceivedBytes = daily.Where(entry => entry.Log.ClientType == ClientTypes.MiniProgram).Sum(entry => entry.Log.ReceivedBytes);
                        var miniProgramSentBytes = daily.Where(entry => entry.Log.ClientType == ClientTypes.MiniProgram).Sum(entry => entry.Log.SentBytes);
                        var changed = await db.Updateable<RequestDaily>()
                            .SetColumns(x => new RequestDaily { Requests = x.Requests + count, Failures = x.Failures + failures,
                                WebRequests = x.WebRequests + webRequests,
                                WebFailures = x.WebFailures + webFailures,
                                WebReceivedBytes = x.WebReceivedBytes + webReceivedBytes,
                                WebSentBytes = x.WebSentBytes + webSentBytes,
                                MiniProgramRequests = x.MiniProgramRequests + miniProgramRequests,
                                MiniProgramFailures = x.MiniProgramFailures + miniProgramFailures,
                                MiniProgramReceivedBytes = x.MiniProgramReceivedBytes + miniProgramReceivedBytes,
                                MiniProgramSentBytes = x.MiniProgramSentBytes + miniProgramSentBytes })
                            .Where(x => x.OrganizationId == daily.Key.OrganizationId && x.Day == daily.Key.Day).ExecuteCommandAsync();
                        if (changed == 0) await db.Insertable(new RequestDaily { OrganizationId = daily.Key.OrganizationId,
                            Day = daily.Key.Day, Requests = count, Failures = failures,
                            WebRequests = webRequests, WebFailures = webFailures, WebReceivedBytes = webReceivedBytes, WebSentBytes = webSentBytes, MiniProgramRequests = miniProgramRequests, MiniProgramFailures = miniProgramFailures, MiniProgramReceivedBytes = miniProgramReceivedBytes, MiniProgramSentBytes = miniProgramSentBytes }).ExecuteCommandAsync();
                    }
                    await db.Ado.CommitTranAsync();
                }
                catch (Exception error)
                {
                    try { await db.Ado.RollbackTranAsync(); }
                    catch (Exception rollback) { logger.LogError(rollback, "操作日志事务回滚失败"); }
                    logger.LogError(error, "操作日志批量保存失败 记录数 {Count}", group.Count());
                }
            }
        }
    }

    /// <summary>
    /// 停止接收新记录并在主机允许的时间内排空队列
    /// </summary>
    /// <param name="cancellationToken">主机停机期限</param>
    /// <returns>停止任务</returns>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        pending.Writer.TryComplete();
        await base.StopAsync(cancellationToken);
    }

    /// <summary>
    /// 日志写入的目标数据库和保留策略
    /// </summary>
    private sealed record Entry(string Database, OperationLog Log, bool Retain);
}
