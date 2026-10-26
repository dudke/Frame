// 页面路由 /logs/job-logs
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Services;
using API.Domains.Logs.Entities;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Configuration.Controllers;
/// <summary>
/// 任务运行日志页面接口 与主入口共用授权及业务服务
/// </summary>
[ApiController, Authorize, Route("api/job-maintenance"), ResourcePermission("scheduled-jobs")]
public sealed class JobLogsController(JobAdminService pageService) : ControllerBase
{
    /// <summary>
    /// 分页读取运行日志 固定 jobId 条件与字段查询取交集
    /// </summary>
    /// <param name="page">页码 从一开始</param>
    /// <param name="pageSize">每页记录数</param>
    /// <param name="jobId">固定任务主键 为空时查询全部可访问任务</param>
    /// <param name="search">兼容的关键词筛选</param>
    /// <param name="status">运行状态筛选</param>
    /// <param name="filters">统一字段查询条件 JSON</param>
    /// <returns>包含分页记录 总数及请求链路标识的统一响应</returns>
    [HttpGet("logs"), Permission("job-logs:read")] public async Task<ApiResponse<PageResponse<ScheduledJobRun>>> Logs(int page = 1, int pageSize = 20, long? jobId = null, string? search = null, string? status = null, string? filters = null) => ApiResponse<PageResponse<ScheduledJobRun>>.Create(HttpContext, await pageService.LogsAsync(page, pageSize, jobId, search, status, filters));
}
