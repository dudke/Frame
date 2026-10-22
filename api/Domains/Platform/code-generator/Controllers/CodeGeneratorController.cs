// 页面路由 /platform/code-generator
using API.Domains.Platform.Dtos;
using API.Domains.Platform.Entities;
using API.Domains.Platform.Services;
// 系统管理代码生成 HTTP 接口
using API.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using API.Tools.Common;
namespace API.Domains.Platform.Controllers;
/// <summary>
/// 代码生成接口 仅开发环境全局管理员可用
/// </summary>
/// <param name="service">生成业务服务</param>
[ApiController]
[Authorize]
[Route("api/code-generator")]
public sealed class CodeGeneratorController(CodeGeneratorService service) : ControllerBase
{
    /// <summary>
    /// 分页读取当前组织的预览及生成历史
    /// </summary>
    /// <param name="input">分页参数</param>
    /// <returns>操作概要</returns>
    [HttpGet("history")]
    [Permission("code-generator:read")]
    public async Task<ApiResponse<PageResponse<CodeGenerationHistory>>> HistoryAsync([FromQuery] PageQuery input)
        => ApiResponse<PageResponse<CodeGenerationHistory>>.Create(HttpContext, await service.HistoryAsync(input));
    /// <summary>
    /// 读取一次操作的完整表结构及前后端源码
    /// </summary>
    /// <param name="id">历史记录标识</param>
    /// <returns>代码快照</returns>
    [HttpGet("history/{id:long}")]
    [Permission("code-generator:read")]
    public async Task<ApiResponse<GeneratorHistoryDetail>> HistoryDetailAsync(long id)
        => ApiResponse<GeneratorHistoryDetail>.Create(HttpContext, await service.HistoryDetailAsync(id));
    /// <summary>
    /// 删除历史 保留生成文件和菜单
    /// </summary>
    /// <param name="id">历史记录标识</param>
    /// <returns>删除结果</returns>
    [HttpDelete("history/{id:long}"), Permission("code-generator:delete")]
    public async Task<ApiResponse<object>> DeleteHistoryAsync(long id)
    {
        await service.DeleteHistoryAsync(id);
        return ApiResponse<object>.Create(HttpContext, new { deleted = true });
    }

    /// <summary>
    /// 查询生成完成状态 用于开发模式刷新后恢复结果
    /// </summary>
    /// <param name="tableName">表名称</param>
    /// <returns>是否生成完成</returns>
    [HttpGet("status")]
    [Permission("code-generator:read")]
    public async Task<ApiResponse<bool>> StatusAsync([FromQuery] string tableName)
        => ApiResponse<bool>.Create(HttpContext, await service.StatusAsync(tableName));
    /// <summary>
    /// 预览全部生成文件
    /// </summary>
    /// <param name="input">手工表结构</param>
    /// <returns>文件路径与源码</returns>
    [HttpPost("preview")]
    [Permission("code-generator:read")]
    public async Task<ApiResponse<List<GeneratedFile>>> PreviewAsync(GeneratorInput input)
        => ApiResponse<List<GeneratedFile>>.Create(HttpContext, await service.PreviewAsync(input));
    /// <summary>
    /// 一键写入前后端文件与当前组织菜单
    /// </summary>
    /// <param name="input">手工表结构</param>
    /// <returns>生成路径</returns>
    [HttpPost("generate")]
    [Permission("code-generator:create")]
    public async Task<ApiResponse<string[]>> GenerateAsync(GeneratorInput input)
        => ApiResponse<string[]>.Create(HttpContext, await service.GenerateAsync(input));
}
