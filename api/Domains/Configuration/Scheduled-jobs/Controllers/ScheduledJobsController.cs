// 页面路由 /configuration/scheduled-jobs
using API.Domains.Configuration.Dtos;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Services;
using API.Domains.Logs.Entities;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Configuration.Controllers;
/// <summary>
/// 数据库任务维护 即时执行及运行日志接口
/// </summary>
/// <param name="service">对应模块的业务服务</param>
[ApiController, Authorize, Route("api/job-maintenance"), ResourcePermission("scheduled-jobs")]
public sealed class ScheduledJobsController(JobAdminService service) : ControllerBase
{
    /// <summary>
    /// 页面入口共用的业务服务
    /// </summary>
    private readonly JobAdminService pageService = service;
    /// <summary>
    /// 分页查询任务 支持公共字段查询 JSON
    /// </summary>
    /// <param name="page">页码 从一开始</param>
    /// <param name="pageSize">每页记录数</param>
    /// <param name="search">兼容的关键词筛选</param>
    /// <param name="filters">统一字段查询条件 JSON</param>
    /// <returns>包含分页记录 总数及请求链路标识的统一响应</returns>
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<PageResponse<ManagedScheduledJob>>> Page(int page = 1, int pageSize = 20, string? search = null, string? filters = null) => ApiResponse<PageResponse<ManagedScheduledJob>>.Create(HttpContext, await pageService.PageAsync(page, pageSize, search, filters));
    /// <summary>
    /// 保存任务定义并同步 Quartz 调度
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <param name="id">记录主键</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPost, ResourceAction("update")] public async Task<ApiResponse<ManagedScheduledJob>> Save(ManagedJobInput input, long? id = null) => ApiResponse<ManagedScheduledJob>.Create(HttpContext, await pageService.SaveAsync(id, input));
    /// <summary>
    /// 提交立即执行请求 通过运行日志查看结果
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPost("{id:long}/trigger"), ResourceAction("trigger")] public async Task<ApiResponse<object>> Trigger(long id, CancellationToken ct) { await pageService.TriggerAsync(id, ct); return ApiResponse<object>.Create(HttpContext, null); }
    /// <summary>
    /// 软删除任务并移除调度
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpDelete("{id:long}"), ResourceAction("delete")] public async Task<ApiResponse<object>> Delete(long id) { await pageService.DeleteAsync(id); return ApiResponse<object>.Create(HttpContext, null); }
}
