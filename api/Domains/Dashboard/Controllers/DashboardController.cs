using API.Domains.Dashboard.Services;
using API.Domains.Logs.Services;
// 工作台统计 HTTP 接口
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Dashboard.Controllers;
/// <summary>
/// 工作台统计接口
/// </summary>
/// <param name="service">统计业务</param>
/// <param name="monitor">主机实时监控</param>
/// <param name="infrastructure">基础设施概况</param>
/// <param name="alerts">异常及慢接口监控</param>
/// <param name="presence">在线人数及趋势</param>
[ApiController, Authorize, AuthenticatedOnly, Route("api/dashboard")]
public sealed class DashboardController(DashboardService service, SystemMonitorService monitor, InfrastructureOverviewService infrastructure, AlertMonitorService alerts, PresenceService presence) : ControllerBase
{
    /// <summary>
    /// 读取当前组织及角色数据范围内的在线人数与趋势
    /// </summary>
    /// <returns>实时在线快照</returns>
    [HttpGet("presence")]
    public async Task<ApiResponse<object>> Presence() => ApiResponse<object>.Create(HttpContext, await presence.SnapshotAsync());
    /// <summary>
    /// 读取权限范围内的异常告警与慢接口监控
    /// </summary>
    /// <returns>告警趋势及接口排行</returns>
    [HttpGet("alerts")]
    public async Task<ApiResponse<object>> Alerts() => ApiResponse<object>.Create(HttpContext, await alerts.SnapshotAsync());
    /// <summary>
    /// 确认异常告警
    /// </summary>
    /// <param name="id">异常记录主键</param>
    /// <returns>确认结果</returns>
    [HttpPost("alerts/{id:long}/acknowledge"), Permission("exception-logs:acknowledge")]
    public async Task<ApiResponse<object>> Acknowledge(long id) { await alerts.AcknowledgeAsync(id); return ApiResponse<object>.Create(HttpContext, null); }
    /// <summary>
    /// 读取当前组织的基础设施运行概况
    /// </summary>
    /// <returns>基础设施统计响应</returns>
    [HttpGet("infrastructure")]
    public async Task<ApiResponse<object>> Infrastructure() => ApiResponse<object>.Create(HttpContext, await infrastructure.SnapshotAsync());
    /// <summary>
    /// 当前 API 主机实时运行指标 不修改服务或数据库状态
    /// </summary>
    /// <returns>CPU 磁盘 内存 运行时长及数据库连通状态</returns>
    [HttpGet("system")]
    public async Task<ApiResponse<object>> SystemAsync() => ApiResponse<object>.Create(HttpContext, await monitor.SnapshotAsync());
    /// <summary>
    /// 读取当前数据范围内的工作台统计
    /// </summary>
    /// <returns>统计指标与趋势</returns>
    [HttpGet]
    public async Task<ApiResponse<object>> OverviewAsync() => ApiResponse<object>.Create(HttpContext, await service.OverviewAsync());
}
