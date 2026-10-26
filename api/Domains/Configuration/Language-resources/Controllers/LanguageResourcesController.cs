// 页面路由 /configuration/language-resources
using API.Domains.Configuration.Dtos;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Configuration.Controllers;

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
        var values = HttpContext.Items[ApiMessages.FrontendItemKey] as Dictionary<string, Dictionary<string, string>> ?? [];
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
