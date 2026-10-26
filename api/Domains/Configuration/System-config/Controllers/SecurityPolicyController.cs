// 页面路由 /configuration/system-config
using API.Domains.Configuration.Dtos;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Configuration.Controllers;

/// <summary>
/// 平台账号安全策略接口
/// </summary>
/// <param name="service">平台策略服务</param>
[ApiController, Authorize, Route("api/security-policy"), ResourcePermission("system-config")]
public sealed class SecurityPolicyController(SecurityPolicyService service) : ControllerBase
{
    /// <summary>
    /// 平台管理员读取共享账号策略
    /// </summary>
    /// <returns>平台策略</returns>
    [HttpGet, Permission("security-policy:read")]
    public async Task<ApiResponse<SecurityPolicy>> Get() => ApiResponse<SecurityPolicy>.Create(HttpContext, await service.GetAsync());
    /// <summary>
    /// 平台管理员保存共享账号策略
    /// </summary>
    /// <param name="input">策略参数</param>
    /// <returns>保存结果</returns>
    [HttpPut, Permission("security-policy:update")]
    public async Task<ApiResponse<object>> Save(SecurityPolicyInput input)
    {
        await service.SaveAsync(input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
}
