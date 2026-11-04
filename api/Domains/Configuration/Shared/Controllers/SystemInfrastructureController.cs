// 页面路由 /configuration/system-config
// 页面路由 /configuration/dictionary
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Configuration.Controllers;

/// <summary>
/// 当前登录组织的系统配置 字典和流水号
/// </summary>
/// <param name="service">对应模块的业务服务</param>
[ApiController, Authorize, Route("api/system")]
public sealed class SystemInfrastructureController(SystemInfrastructureService service) : ControllerBase
{
    /// <summary>
    /// 页面入口共用的业务服务
    /// </summary>
    private readonly SystemInfrastructureService pageService = service;
    /// <summary>
    /// 登录用户获取当前组织的界面参数
    /// </summary>
    [HttpGet("appearance"), AuthenticatedOnly]
    public async Task<ApiResponse<object>> Appearance() => ApiResponse<object>.Create(HttpContext, await pageService.AppearanceAsync());
    /// <summary>
    /// 一次返回界面配置 运行限制和本版本已整理的翻译
    /// </summary>
    /// <returns>当前组织非敏感界面资源</returns>
    [HttpGet("runtime-resources"), AuthenticatedOnly]
    public async Task<ApiResponse<object>> Resources([FromQuery] string? knownVersion = null)
    {
        var version = HttpContext.Response.Headers["X-Runtime-Version"].ToString();
        if (version.Length == 0) version = "0";
        return ApiResponse<object>.Create(HttpContext, new {
            appearance = await pageService.AppearanceAsync(), version,
            // 客户端已有同版本翻译时只返回最新界面配置，不重复传输整份语言资源。
            translations = knownVersion == version ? null : HttpContext.Items[ApiMessages.FrontendItemKey] as Dictionary<string, Dictionary<string, string>> ?? [] });
    }
    /// <summary>
    /// 业务表单获取当前组织的启用字典选项
    /// </summary>
    [HttpGet("dictionary-options/{type}"), AuthenticatedOnly]
    public async Task<ApiResponse<DorpOption[]>> Options(string type, [FromQuery] DorpQuery input)
        => ApiResponse<DorpOption[]>.Create(HttpContext, await pageService.DictionaryOptionsAsync(type, input));
}
