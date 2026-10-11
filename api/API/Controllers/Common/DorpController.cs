using API.Common;
using API.Infrastructure;
using API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
namespace API.Controllers;

/// <summary>
/// 统一下拉查询入口 显示名称 提交编码 业务层单独检查资源权限
/// </summary>
/// <param name="service">下拉业务服务</param>
[ApiController]
[Authorize]
[AuthenticatedOnly]
[Route("api/dorp")]
public sealed class DorpController(DorpService service) : ControllerBase
{
    #region 枚举下拉
    /// <summary>
    /// HTTP 响应状态枚举下拉 数值编码用于日志查询
    /// </summary>
    /// <param name="input">关键字 编码及分页</param>
    /// <returns>状态码和枚举名称</returns>
    [HttpGet("enum-http-status-code")]
    public ApiResponse<PageResponse<DorpOption>> HttpStatusCodes([FromQuery] DorpQuery input)
        => ApiResponse<PageResponse<DorpOption>>.Create(HttpContext, service.EnumPage<HttpStatusCode>(input));
    #endregion

    /// <summary>
    /// 按名称或编码搜索 已选编码可精确回显
    /// </summary>
    /// <param name="resource">已注册的资源</param>
    /// <param name="input">关键字编码及分页</param>
    /// <returns>统一下拉选项</returns>
    [HttpGet("{resource}")]
    public async Task<ApiResponse<PageResponse<DorpOption>>> PageAsync(string resource, [FromQuery] DorpQuery input)
        => ApiResponse<PageResponse<DorpOption>>.Create(HttpContext, await service.PageAsync(resource, input));
}
