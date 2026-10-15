using API.Entities;
using API.Infrastructure;
using API.Services;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace API.Controllers;

/// <summary>
/// 系统配置输入 允许空配置值
/// </summary>
/// <param name="Name">名称</param>
/// <param name="Value">待保存的值</param>
public sealed record ConfigInput([Required, StringLength(100)] string Name, [Required(AllowEmptyStrings = true), StringLength(16000)] string Value,
    [Required(AllowEmptyStrings = true), StringLength(1000)] string Remark = "");
/// <summary>
/// 字典条目名称 排序及启用状态
/// </summary>
/// <param name="Name">名称</param>
/// <param name="Sort">排序值</param>
/// <param name="Enabled">是否启用</param>
public sealed record DictionaryInput([Required, StringLength(100)] string Name, int Sort = 0, bool Enabled = true,
    [Required(AllowEmptyStrings = true), StringLength(1000)] string Remark = "");

/// <summary>字典类型的中文名称、用途与状态。</summary>
public sealed record DictionaryTypeInput([Required, StringLength(100)] string Name,
    [Required(AllowEmptyStrings = true), StringLength(1000)] string Remark = "", bool Enabled = true);

/// <summary>
/// 当前登录组织的系统配置 字典和流水号
/// </summary>
/// <param name="service">对应模块的业务服务</param>
[ApiController, Authorize, Route("api/system")]
public sealed class SystemInfrastructureController(SystemInfrastructureService service) : ControllerBase
{
    /// <summary>登录用户获取当前组织的界面参数。</summary>
    [HttpGet("appearance"), AuthenticatedOnly]
    public async Task<ApiResponse<object>> Appearance() => ApiResponse<object>.Create(HttpContext, await service.AppearanceAsync());

    /// <summary>业务表单获取当前组织的启用字典选项。</summary>
    [HttpGet("dictionary-options/{type}"), AuthenticatedOnly]
    public async Task<ApiResponse<List<DictionaryItem>>> Options(string type)
        => ApiResponse<List<DictionaryItem>>.Create(HttpContext, await service.DictionaryOptionsAsync(type));

    /// <summary>列出字典类型元数据。</summary>
    [HttpGet("dictionary-definitions"), Permission("dictionary:read")]
    public async Task<ApiResponse<List<DictionaryType>>> Definitions()
        => ApiResponse<List<DictionaryType>>.Create(HttpContext, await service.DictionaryDefinitionsAsync());

    /// <summary>保存字典类型。</summary>
    [HttpPut("dictionary-definitions/{code}"), Permission("dictionary:update")]
    public async Task<ApiResponse<object>> SaveDefinition(string code, DictionaryTypeInput input)
    {
        await service.SaveDictionaryDefinitionAsync(code, input.Name, input.Remark, input.Enabled);
        return ApiResponse<object>.Create(HttpContext, null);
    }

    /// <summary>删除空字典类型。</summary>
    [HttpDelete("dictionary-definitions/{code}"), Permission("dictionary:delete")]
    public async Task<ApiResponse<object>> DeleteDefinition(string code)
    {
        await service.DeleteDictionaryDefinitionAsync(code);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>删除当前组织指定编码的系统配置。</summary>
    [HttpDelete("configs/{code}"), Permission("system-config:delete")]
    public async Task<ApiResponse<object>> DeleteConfig(string code)
    {
        await service.DeleteConfigAsync(code);
        return ApiResponse<object>.Create(HttpContext, null);
    }

    /// <summary>读取当前组织已有的业务字典类型。</summary>
    [HttpGet("dictionary-types"), Permission("dictionary:read")]
    public async Task<ApiResponse<List<string>>> DictionaryTypes()
        => ApiResponse<List<string>>.Create(HttpContext, await service.DictionaryTypesAsync());
    /// <summary>
    /// 读取当前组织系统配置列表
    /// </summary>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    [HttpGet("configs"), Permission("system-config:read")]
    public async Task<ApiResponse<List<SystemConfig>>> Configs() => ApiResponse<List<SystemConfig>>.Create(HttpContext, await service.ConfigsAsync());
    /// <summary>
    /// 读取指定编码的系统配置
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpGet("configs/{code}"), Permission("system-config:read")]
    public async Task<ApiResponse<SystemConfig?>> Config(string code) => ApiResponse<SystemConfig?>.Create(HttpContext, await service.ConfigAsync(code));
    /// <summary>
    /// 新增或更新指定编码的配置
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPut("configs/{code}"), Permission("system-config:update")]
    public async Task<ApiResponse<object>> SaveConfig(string code, ConfigInput input)
    {
        await service.SaveConfigAsync(code, input.Name, input.Value, input.Remark);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 按类型查询组织字典项
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="includeDisabled">是否包含停用条目</param>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    [HttpGet("dictionaries/{type}"), Permission("dictionary:read")]
    public async Task<ApiResponse<List<DictionaryItem>>> Dictionary(string type, bool includeDisabled = false)
        => ApiResponse<List<DictionaryItem>>.Create(HttpContext, await service.DictionaryAsync(type, includeDisabled));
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
        await service.SaveDictionaryAsync(type, code, input.Name, input.Sort, input.Enabled, input.Remark);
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
        await service.DeleteDictionaryAsync(type, code);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 获取当前组织序列下一个原子递增值
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPost("sequences/{code}/next"), Permission("sequence:next")]
    public async Task<ApiResponse<long>> Next(string code) => ApiResponse<long>.Create(HttpContext, await service.NextAsync(code));
}
