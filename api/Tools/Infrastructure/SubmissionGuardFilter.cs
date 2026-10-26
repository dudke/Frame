using API.Common.Services;
using API.Common.Entities;
using API.Common.Repositories;
using API.Authentication.Services;
using API.Tools.Common;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Options;
using SqlSugar;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace API.Infrastructure;
/// <summary>
/// 仅供无副作用的批量查询跳过重复写入保护
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ReadOnlyQueryAttribute : Attribute;
/// <summary>已在业务事务内实现持久化幂等或单调更新的账号接口，重试返回原结果。</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class PersistentAccountCommandsAttribute : Attribute;
/// <summary>
/// 数据库原子占用提交指纹 跨实例拒绝在途及短时间重复写请求
/// </summary>
/// <param name="connections">注入的请求数据库连接</param>
/// <param name="unit">租约事务边界</param>
/// <param name="organization">目标组织上下文</param>
/// <param name="configuration">重复提交窗口配置</param>
/// <param name="json">接口序列化选项</param>
/// <param name="logger">提交租约清理异常日志</param>
public sealed class SubmissionGuardFilter(DatabaseConnections connections, DatabaseUnitOfWork unit, OrganizationContext organization, IConfiguration configuration,
    IOptions<Microsoft.AspNetCore.Mvc.JsonOptions> json, ILogger<SubmissionGuardFilter> logger) : IAsyncActionFilter
{
    /// <summary>
    /// 对已授权 JSON 写操作执行防重复控制 失败请求立即释放指纹
    /// </summary>
    /// <param name="context">操作上下文</param>
    /// <param name="next">后续操作</param>
    /// <returns>操作完成任务</returns>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        if (context.ActionDescriptor.EndpointMetadata.OfType<ReadOnlyQueryAttribute>().Any()
            || context.ActionDescriptor.EndpointMetadata.OfType<PersistentAccountCommandsAttribute>().Any()) { await next(); return; }
        if (http.User.Identity?.IsAuthenticated != true
            || http.Request.Method is not ("POST" or "PUT" or "PATCH" or "DELETE")
            || http.Request.HasFormContentType || !configuration.GetValue("SubmissionGuard:Enabled", true))
        { await next(); return; }
        var args = context.ActionArguments.Where(x => x.Value is not CancellationToken)
            .OrderBy(x => x.Key, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.Value);
        var payload = JsonSerializer.Serialize(args, json.Value.JsonSerializerOptions);
        var actor = CurrentUser.ActorId(http) ?? 0;
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{actor}:{((http.Request.Path.StartsWithSegments("/api/personal") || http.Request.Path.StartsWithSegments("/api/games")) ? 0 : organization.Id ?? 0)}:{http.Request.Method}:{http.Request.Path}:{http.Request.QueryString}:{payload}")));
        var lease = Math.Clamp(configuration.GetValue("SubmissionGuard:InFlightSeconds", 300), 30, 1800);
        var window = Math.Clamp(configuration.GetValue("SubmissionGuard:WindowMilliseconds", 1500), 100, 10000);
        var db = connections.Catalog;
        var id = SnowFlakeSingle.Instance.NextId();
        // 租约只在短事务内抢占 业务执行不持有此锁 其他请求能立即识别在途租约
        var acquired = await unit.ExecuteAsync(async () =>
        {
            var now = DateTime.UtcNow;
            var previous = await db.Queryable<RequestSubmission>().Where(x => x.Fingerprint == fingerprint).FirstAsync();
            if (previous is not null && UtcTime.FromDatabase(previous.ExpiresAt) > now) return false;
            if (previous is not null) await db.Deleteable<RequestSubmission>().In(previous.Id).ExecuteCommandAsync();
            await db.Insertable(new RequestSubmission { Id = id, CreatedAt = now, OrganizationId = (http.Request.Path.StartsWithSegments("/api/personal") || http.Request.Path.StartsWithSegments("/api/games")) ? null : organization.Id,
                CreatedByUserId = actor, Fingerprint = fingerprint, ExpiresAt = now.AddSeconds(lease) }).ExecuteCommandAsync();
            return true;
        }, "submission:" + fingerprint, catalog: true);
        if (!acquired) throw new BusinessException("请勿重复提交，请稍后重试", HttpStatusCode.Conflict);
        var success = false;
        try
        {
            var result = await next();
            success = (result.Exception is null || result.ExceptionHandled)
                && !(result.Result is IStatusCodeActionResult status && status.StatusCode >= 400);
        }
        finally
        {
            try
            {
                if (success) await db.Updateable<RequestSubmission>()
                    .SetColumns(x => new RequestSubmission { ExpiresAt = DateTime.UtcNow.AddMilliseconds(window) })
                    .Where(x => x.Fingerprint == fingerprint && x.Id == id).ExecuteCommandAsync();
                else await db.Deleteable<RequestSubmission>().Where(x => x.Fingerprint == fingerprint && x.Id == id).ExecuteCommandAsync();
                if (Random.Shared.Next(100) == 0)
                {
                    var before = DateTime.UtcNow.AddHours(-1);
                    var expired = await db.Queryable<RequestSubmission>().Where(x => x.ExpiresAt < before).Take(1000).Select(x => x.Id).ToListAsync();
                    if (expired.Count > 0) await db.Deleteable<RequestSubmission>().In(expired).ExecuteCommandAsync();
                }
            }
            catch (Exception ex) { logger.LogError(ex, "提交保护清理失败"); }
        }
    }
}
