// 页面路由 /configuration/dictionary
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
/// 字典页面接口 与主入口共用授权及业务服务
/// </summary>
[ApiController, Authorize, Route("api/system")]
public sealed class DictionaryController(SystemInfrastructureService pageService) : ControllerBase
{
    /// <summary>
    /// 列出字典类型元数据
    /// </summary>
    [HttpGet("dictionary-definitions"), Permission("dictionary:read")]
    public async Task<ApiResponse<List<DictionaryDefinitionDto>>> Definitions()
        => ApiResponse<List<DictionaryDefinitionDto>>.Create(HttpContext, await pageService.DictionaryDefinitionsAsync());
    /// <summary>
    /// 保存字典类型
    /// </summary>
    /// <param name="code">连接配置编码</param>
    /// <param name="input">类型名称 启用状态与说明</param>
    [HttpPut("dictionary-definitions/{code}"), Permission("dictionary:update")]
    public async Task<ApiResponse<object>> SaveDefinition(string code, DictionaryTypeInput input)
    {
        await pageService.SaveDictionaryDefinitionAsync(code, input.Name, input.Remark, input.Enabled, input.Category);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 删除空字典类型
    /// </summary>
    /// <param name="code">连接配置编码</param>
    [HttpDelete("dictionary-definitions/{code}"), Permission("dictionary:delete")]
    public async Task<ApiResponse<object>> DeleteDefinition(string code)
    {
        await pageService.DeleteDictionaryDefinitionAsync(code);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 读取当前组织已有的业务字典类型
    /// </summary>
    [HttpGet("dictionary-types"), Permission("dictionary:read")]
    public async Task<ApiResponse<List<string>>> DictionaryTypes()
        => ApiResponse<List<string>>.Create(HttpContext, await pageService.DictionaryTypesAsync());
    /// <summary>
    /// 按类型查询组织字典项
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="includeDisabled">是否包含停用条目</param>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    [HttpGet("dictionaries/{type}"), Permission("dictionary:read")]
    public async Task<ApiResponse<List<DictionaryItemDto>>> Dictionary(string type, bool includeDisabled = false)
        => ApiResponse<List<DictionaryItemDto>>.Create(HttpContext, await pageService.DictionaryAsync(type, includeDisabled));
    /// <summary>
    /// 保存指定类型及编码的字典项
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="code">组织内业务编码</param>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPut("dictionaries/{type}/{code}"), Permission("dictionary:update")]
    public async Task<ApiResponse<object>> SaveDictionary(string type, string code, DictionaryInput input)
    {
        await pageService.SaveDictionaryAsync(type, code, input.Name, input.Sort, input.Enabled, input.Remark);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 软删除指定类型及编码的字典项
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="code">组织内业务编码</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpDelete("dictionaries/{type}/{code}"), Permission("dictionary:delete")]
    public async Task<ApiResponse<object>> DeleteDictionary(string type, string code)
    {
        await pageService.DeleteDictionaryAsync(type, code);
        return ApiResponse<object>.Create(HttpContext, null);
    }
}
