// 页面路由 /platform/organization-applications
using API.Domains.Platform.Dtos;
using API.Domains.Platform.Entities;
using API.Domains.Platform.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Platform.Controllers;
/// <summary>
/// 平台主库组织申请记录 仅平台管理员可读取及审核
/// </summary>
/// <param name="service">申请业务</param>
[ApiController, Authorize, Route("api/platform/organization-applications")]
public sealed class OrganizationApplicationsController(OrganizationApplicationsService service) : ControllerBase
{
    /// <summary>
    /// 分页读取组织申请
    /// </summary>
    /// <param name="query">标准分页参数</param>
    /// <returns>申请页</returns>
    [HttpGet, Permission("organization-applications:read")]
    public async Task<ApiResponse<object>> Page([FromQuery] PageQuery query) => ApiResponse<object>.Create(HttpContext, await service.PageAsync(query));
    /// <summary>
    /// 申请字段元数据
    /// </summary>
    /// <returns>查询字段</returns>
    [HttpGet("fields"), Permission("organization-applications:read")]
    public ApiResponse<FieldDefinition[]> Fields([FromServices] API.Authentication.Services.CurrentUser current)
    {
        if (!current.IsAdministrator) throw new BusinessException("仅平台管理员可操作", HttpStatusCode.Forbidden);
        return ApiResponse<FieldDefinition[]>.Create(HttpContext, FieldCatalog.For(typeof(OrganizationApplication)));
    }
    /// <summary>
    /// 审核或重试审核后的通知
    /// </summary>
    /// <param name="id">申请标识</param>
    /// <param name="input">审核结果</param>
    /// <returns>审核状态</returns>
    [HttpPost("{id:long}/review"), Permission("organization-applications:review")]
    public async Task<ApiResponse<object>> Review(long id, OrganizationApplicationReview input) => ApiResponse<object>.Create(HttpContext, await service.ReviewAsync(id, input));
}
