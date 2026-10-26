// 页面路由 /system/sessions
using API.Authentication.Entities;
using API.Domains.SystemManagement.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.SystemManagement.Controllers;

/// <summary>
/// 会话查询与撤销
/// </summary>
/// <param name="service">对应模块业务服务</param>
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize]
[Route("api/sessions")]
[ResourcePermission("sessions")]
public sealed class SessionsController(SessionService service) : ControllerBase
{
    /// <summary>
    /// 会话查询字段
    /// </summary>
    /// <returns>字段定义</returns>
    [HttpGet("fields"), ResourceAction("read")]
    public ApiResponse<FieldDefinition[]> Fields() => ApiResponse<FieldDefinition[]>.Create(HttpContext, FieldCatalog.For(typeof(AuthSession)));
    /// <summary>
    /// 查询有效会话记录
    /// </summary>
    /// <param name="query">查询</param>
    /// <returns>分页</returns>
    [HttpGet, ResourceAction("read")]
    public async Task<ApiResponse<PageResponse<AuthSession>>> PageAsync([FromQuery] PageQuery query)
        => ApiResponse<PageResponse<AuthSession>>.Create(HttpContext, await service.PageAsync(query));
    /// <summary>
    /// 撤销会话
    /// </summary>
    /// <param name="id">会话</param>
    /// <returns>结果</returns>
    [HttpDelete("{id:long}"), ResourceAction("delete")]
    public async Task<ApiResponse<object>> RevokeAsync(long id)
    {
        await service.RevokeAsync(id);
        return ApiResponse<object>.Create(HttpContext, null);
    }
}
