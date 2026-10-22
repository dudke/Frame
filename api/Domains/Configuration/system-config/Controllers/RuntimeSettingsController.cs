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
/// 组织运行参数维护接口
/// </summary>
/// <param name="service">运行参数服务</param>
[ApiController, Authorize, Route("api/system/runtime-settings"), ResourcePermission("system-config")]
public sealed class RuntimeSettingsController(RuntimeSettingsService service) : ControllerBase
{
    /// <summary>
    /// 获取可实时生效的组织参数
    /// </summary>
    /// <returns>白名单参数</returns>
    [HttpGet, Permission("system-config:read")]
    public async Task<ApiResponse<RuntimeSettingItem[]>> Get() => ApiResponse<RuntimeSettingItem[]>.Create(HttpContext, await service.ListAsync());
    /// <summary>
    /// 批量保存运行参数
    /// </summary>
    /// <param name="values">编码与参数值</param>
    /// <returns>保存结果</returns>
    [HttpPut, Permission("system-config:update")]
    public async Task<ApiResponse<object>> Save(Dictionary<string, string> values)
    {
        await service.SaveAsync(values);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 删除组织覆盖并恢复服务默认参数
    /// </summary>
    /// <returns>恢复结果</returns>
    [HttpDelete("overrides"), Permission("system-config:update")]
    public async Task<ApiResponse<object>> Reset()
    {
        await service.ResetAsync();
        return ApiResponse<object>.Create(HttpContext, null);
    }

}
