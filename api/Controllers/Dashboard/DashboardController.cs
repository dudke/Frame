// 工作台统计 HTTP 接口
using API.Infrastructure;
using API.Services;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Controllers;
/// <summary>
/// 工作台统计接口
/// </summary>
/// <param name="service">统计业务</param>
/// <param name="monitor">主机实时监控</param>
[ApiController, Authorize, AuthenticatedOnly, Route("api/dashboard")]
public sealed class DashboardController(DashboardService service, SystemMonitorService monitor, InfrastructureOverviewService infrastructure) : ControllerBase
{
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
