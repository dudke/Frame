using API.Common.Services;
using API.Domains.OrganizationManagement.Entities;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
namespace API.Common.Controllers;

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
    /// <summary>
    /// 按键批量获取字典 枚举及实体选项 不改变每个来源的权限
    /// </summary>
    /// <param name="resources">来源键数组</param>
    /// <param name="input">搜索及分页</param>
    /// <returns>来源键到选项的映射</returns>
    [HttpPost("batch"), ReadOnlyQuery]
    public async Task<ApiResponse<Dictionary<string, DorpOption[]>>> Batch([FromBody] string[] resources, [FromQuery] DorpQuery input)
        => ApiResponse<Dictionary<string, DorpOption[]>>.Create(HttpContext, await service.BatchAsync(resources, input));
    #region 枚举下拉
    /// <summary>
    /// HTTP 响应状态枚举下拉 数值编码用于日志查询
    /// </summary>
    /// <param name="input">关键字及编码</param>
    /// <returns>状态码和枚举名称</returns>
    [HttpGet("enum-http-status-code")]
    public async Task<ApiResponse<DorpOption[]>> HttpStatusCodes([FromQuery] DorpQuery input)
        => ApiResponse<DorpOption[]>.Create(HttpContext, await service.ListAsync("enum-http-status-code", input));
    /// <summary>
    /// 角色数据范围枚举 供表单及查询共用
    /// </summary>
    /// <param name="input">搜索及回显</param>
    /// <returns>范围名称及数值编码</returns>
    [HttpGet("enum-data-scope")]
    public async Task<ApiResponse<DorpOption[]>> DataScopes([FromQuery] DorpQuery input)
        => ApiResponse<DorpOption[]>.Create(HttpContext, await service.ListAsync("enum-data-scope", input));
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
