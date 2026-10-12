using API.Entities;
using API.Infrastructure;
using API.Services;
using API.Tools.Common;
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
    /// <param name="input">关键字及编码</param>
    /// <returns>状态码和枚举名称</returns>
    [HttpGet("enum-http-status-code")]
    public ApiResponse<DorpOption[]> HttpStatusCodes([FromQuery] DorpQuery input)
        => ApiResponse<DorpOption[]>.Create(HttpContext, service.EnumList<HttpStatusCode>(input));
    /// <summary>
    /// 角色数据范围枚举 供表单及查询共用
    /// </summary>
    /// <param name="input">搜索及回显</param>
    /// <returns>范围名称及数值编码</returns>
    [HttpGet("enum-data-scope")]
    public ApiResponse<DorpOption[]> DataScopes([FromQuery] DorpQuery input)
        => ApiResponse<DorpOption[]>.Create(HttpContext, service.EnumList<DataScope>(input));
    #endregion

    /// <summary>
    /// 按名称或编码搜索 已选编码可精确回显
    /// </summary>
    /// <param name="resource">已注册的资源</param>
    /// <param name="input">关键字及编码</param>
    /// <returns>统一下拉选项</returns>
    [HttpGet("{resource}")]
    public async Task<ApiResponse<DorpOption[]>> ListAsync(string resource, [FromQuery] DorpQuery input)
        => ApiResponse<DorpOption[]>.Create(HttpContext, await service.ListAsync(resource, input));
}
