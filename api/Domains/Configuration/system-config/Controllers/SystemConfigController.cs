// 页面路由 /configuration/system-config
using API.Domains.Configuration.Dtos;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Configuration.Controllers;

/// <summary>
/// 系统配置页面接口 与主入口共用授权及业务服务
/// </summary>
[ApiController, Authorize, Route("api/system")]
public sealed class SystemConfigController(SystemInfrastructureService pageService) : ControllerBase
{
    /// <summary>
    /// 删除当前组织指定编码的系统配置。
    /// </summary>
    /// <param name="code">连接配置编码</param>
    [HttpDelete("configs/{code}"), Permission("system-config:delete")]
    public async Task<ApiResponse<object>> DeleteConfig(string code)
    {
        await pageService.DeleteConfigAsync(code);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 读取当前组织系统配置列表
    /// </summary>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    [HttpGet("configs"), Permission("system-config:read")]
    public async Task<ApiResponse<List<SystemConfig>>> Configs() => ApiResponse<List<SystemConfig>>.Create(HttpContext, await pageService.ConfigsAsync());
    /// <summary>
    /// 读取指定编码的系统配置
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpGet("configs/{code}"), Permission("system-config:read")]
    public async Task<ApiResponse<SystemConfig?>> Config(string code) => ApiResponse<SystemConfig?>.Create(HttpContext, await pageService.ConfigAsync(code));
    /// <summary>
    /// 新增或更新指定编码的配置
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPut("configs/{code}"), Permission("system-config:update")]
    public async Task<ApiResponse<object>> SaveConfig(string code, ConfigInput input)
    {
        await pageService.SaveConfigAsync(code, input.Name, input.Value, input.Remark);
        return ApiResponse<object>.Create(HttpContext, null);
    }
}
