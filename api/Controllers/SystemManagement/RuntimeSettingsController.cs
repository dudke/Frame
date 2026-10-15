using API.Dtos;
using API.Entities;
using API.Infrastructure;
using API.Services;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Controllers;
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
/// <summary>
/// 组织语言资源维护接口
/// </summary>
/// <param name="service">语言服务</param>
[ApiController, Authorize, Route("api/language-resources")]
public sealed class LanguageResourcesController(LanguageResourceService service) : ControllerBase
{
    /// <summary>
    /// 读取可维护的语言资源
    /// </summary>
    /// <returns>语言资源</returns>
    [HttpGet, Permission("language-resources:read")]
    public async Task<ApiResponse<List<LanguageResourceItem>>> Get() => ApiResponse<List<LanguageResourceItem>>.Create(HttpContext, await service.ListAsync());
    /// <summary>
    /// 登录用户读取本组织的启用文案覆盖
    /// </summary>
    /// <returns>按语言索引的前端文案</returns>
    [HttpGet("runtime"), AuthenticatedOnly]
    public ApiResponse<Dictionary<string, Dictionary<string, string>>> Runtime()
    {
        var rows = HttpContext.Items[ApiMessages.FrontendItemKey] as LanguageResource[] ?? [];
        var values = new Dictionary<string, Dictionary<string, string>>();
        foreach (var row in rows)
        {
            if (!values.TryGetValue(row.Culture, out var language)) values[row.Culture] = language = [];
            language[row.Code] = row.Value;
            if (row.Source.Length > 0)
            {
                language[row.Source] = row.Value;
                if (!values.TryGetValue("zh-CN", out var chinese)) values["zh-CN"] = chinese = [];
                chinese.TryAdd(row.Code, row.Source);
            }
        }
        return ApiResponse<Dictionary<string, Dictionary<string, string>>>.Create(HttpContext, values);
    }
    /// <summary>
    /// 保存组织语言覆盖
    /// </summary>
    /// <param name="code">稳定文案键</param>
    /// <param name="culture">语言编码</param>
    /// <param name="input">翻译内容</param>
    /// <returns>保存结果</returns>
    [HttpPut("{code}/{culture}"), Permission("language-resources:update")]
    public async Task<ApiResponse<object>> Save(string code, string culture, LanguageResourceInput input)
    {
        await service.SaveAsync(code, culture, input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 删除覆盖并恢复内置默认值
    /// </summary>
    /// <param name="code">稳定文案键</param>
    /// <param name="culture">语言编码</param>
    /// <returns>删除结果</returns>
    [HttpDelete("{code}/{culture}"), Permission("language-resources:delete")]
    public async Task<ApiResponse<object>> Delete(string code, string culture)
    {
        await service.DeleteAsync(code, culture);
        return ApiResponse<object>.Create(HttpContext, null);
    }
}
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
