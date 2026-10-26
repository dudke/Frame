using API.Domains.Configuration.Dtos;
using API.Domains.Configuration.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Configuration.Controllers;
/// <summary>
/// 系统配置内的平台注册设置入口
/// </summary>
/// <param name="service">平台注册策略</param>
[ApiController, Authorize, Route("api/system/registration-policy")]
public sealed class RegistrationPolicyController(RegistrationPolicyService service) : ControllerBase
{
    /// <summary>
    /// 平台管理员查看注册策略
    /// </summary>
    /// <returns>非敏感平台策略</returns>
    [HttpGet, Permission("system-config:read")]
    public async Task<ApiResponse<object>> Get([FromServices] API.Authentication.Services.CurrentUser current)
    {
        if (!current.IsAdministrator) throw new BusinessException("仅平台管理员可操作", HttpStatusCode.Forbidden);
        var row = await service.GetAsync();
        return ApiResponse<object>.Create(HttpContext, new { row.DemoRegistrationEnabled, row.OrganizationApplicationsEnabled, row.MiniProgramRegistrationEnabled, row.PublicWebUrl, row.EmailCodeLifetimeSeconds, row.EmailResendSeconds, row.EmailMaxAttempts });
    }
    /// <summary>
    /// 平台管理员维护非敏感注册策略
    /// </summary>
    /// <param name="input">注册策略</param>
    /// <returns>保存结果</returns>
    [HttpPut, Permission("system-config:update")]
    public async Task<ApiResponse<object>> Save(RegistrationPolicyInput input)
    {
        await service.SaveAsync(input.DemoRegistrationEnabled, input.OrganizationApplicationsEnabled, input.MiniProgramRegistrationEnabled, input.PublicWebUrl, input.EmailCodeLifetimeSeconds, input.EmailResendSeconds, input.EmailMaxAttempts);
        return ApiResponse<object>.Create(HttpContext, null);
    }
}
