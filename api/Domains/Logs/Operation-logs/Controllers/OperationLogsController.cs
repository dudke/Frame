// 页面路由 /logs/operation-logs
using API.Domains.Logs.Entities;
using API.Domains.Logs.Services;
// 登录记录与操作审计 HTTP 接口
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Logs.Controllers;

/// <summary>
/// 操作审计只读查询接口
/// </summary>
/// <param name="service">日志业务服务</param>
[ApiController]
[Authorize]
[Route("api/operation-logs")]
[ResourcePermission("operation-logs")]
public sealed class OperationLogsController(LogService service) : ControllerBase
{
    /// <summary>
    /// 日志可查询字段
    /// </summary>
    /// <returns>字段定义</returns>
    [HttpGet("fields"), ResourceAction("read")]
    public ApiResponse<FieldDefinition[]> Fields() => ApiResponse<FieldDefinition[]>.Create(HttpContext, FieldCatalog.For(typeof(OperationLog)));

    /// <summary>
    /// 分页查询操作日志 按角色过滤可见数据
    /// </summary>
    /// <param name="input">分页条件</param>
    /// <returns>操作审计分页</returns>
    [HttpGet]
    [ResourceAction("read")]
    public async Task<ApiResponse<PageResponse<OperationLog>>> PageAsync([FromQuery] PageQuery input)
        => ApiResponse<PageResponse<OperationLog>>.Create(HttpContext, await service.OperationsAsync(input));
}
