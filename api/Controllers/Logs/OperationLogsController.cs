// 登录记录与操作审计 HTTP 接口
using API.Entities;
using API.Infrastructure;
using API.Services;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;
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
/// <summary>
/// 登录日志只读查询接口
/// </summary>
/// <param name="service">日志业务服务</param>
[ApiController]
[Authorize]
[Route("api/login-logs")]
[ResourcePermission("login-logs")]
public sealed class LoginLogsController(LogService service) : ControllerBase
{
    /// <summary>
    /// 日志可查询字段
    /// </summary>
    /// <returns>字段定义</returns>
    [HttpGet("fields"), ResourceAction("read")]
    public ApiResponse<FieldDefinition[]> Fields() => ApiResponse<FieldDefinition[]>.Create(HttpContext, FieldCatalog.For(typeof(LoginLog)));

    /// <summary>
    /// 分页查询登录日志 成功与失败均保留
    /// </summary>
    /// <param name="input">分页条件</param>
    /// <returns>登录记录分页</returns>
    [HttpGet]
    [ResourceAction("read")]
    public async Task<ApiResponse<PageResponse<LoginLog>>> PageAsync([FromQuery] PageQuery input)
        => ApiResponse<PageResponse<LoginLog>>.Create(HttpContext, await service.LoginsAsync(input));
}
