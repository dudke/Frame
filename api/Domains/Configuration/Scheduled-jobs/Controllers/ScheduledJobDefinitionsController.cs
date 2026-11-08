// 页面路由 /configuration/scheduled-jobs
using API.Domains.Configuration.Services;
using API.Domains.Configuration.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Configuration.Controllers;

/// <summary>
/// 应用配置中的静态任务查询及手动触发接口
/// </summary>
/// <param name="service">对应模块的业务服务</param>
[ApiController, Authorize, Route("api/scheduled-jobs"), ResourcePermission("scheduled-jobs")]
public sealed class ScheduledJobDefinitionsController(ScheduledJobService service) : ControllerBase
{
    /// <summary>
    /// 读取已配置的静态任务及调度状态
    /// </summary>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpGet, ResourceAction("read")]
    public ApiResponse<object> List() => ApiResponse<object>.Create(HttpContext, service.List());
    /// <summary>读取本实例的内置 Quartz 任务。</summary>
    [HttpGet("internal"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Internal(CancellationToken cancellationToken) => ApiResponse<object>.Create(HttpContext, await service.InternalAsync(cancellationToken));
    [HttpPut("internal/{name}/enabled"), ResourceAction("update")]
    public async Task<ApiResponse<object>> SetInternalEnabled(string name, [FromBody] InternalJobEnabledInput input) { await service.SetInternalEnabledAsync(name, input.Enabled); return ApiResponse<object>.Create(HttpContext, null); }
    [HttpGet("internal/{name}/logs"), Permission("job-logs:read")]
    public async Task<ApiResponse<object>> InternalLogs(string name) => ApiResponse<object>.Create(HttpContext, await service.InternalLogsAsync(name));
    /// <summary>
    /// 按配置任务名称触发一次执行
    /// </summary>
    /// <param name="name">名称</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPost("{name}/trigger"), ResourceAction("trigger")]
    public async Task<ApiResponse<object>> Trigger(string name, CancellationToken cancellationToken)
    {
        await service.TriggerAsync(name, cancellationToken);
        return ApiResponse<object>.Create(HttpContext, null);
    }
}
