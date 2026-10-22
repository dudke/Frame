// 页面路由 /personal/notes/notebooks
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Controllers;

/// <summary>
/// 便签本页面接口 保留独立授权并复用所属功能业务服务
/// </summary>
/// <param name="pageService">所属功能共用业务服务</param>
[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/personal/notes"), ResourcePermission("notes")]
public sealed class NotesNotebooksController(NotesService pageService) : ControllerBase
{
    /// <summary>
    /// 查询本人便签本和数量
    /// </summary>
    /// <returns>便签本集合</returns>
    [HttpGet("notebooks"), Permission("notebooks:read")]
    public async Task<ApiResponse<object>> Notebooks() => ApiResponse<object>.Create(HttpContext, await pageService.NotebooksAsync());
    /// <summary>
    /// 创建本人便签本
    /// </summary>
    /// <param name="input">名称</param>
    /// <returns>保存结果</returns>
    [HttpPost("notebooks"), Permission("notebooks:create")]
    public async Task<ApiResponse<object>> CreateNotebook(NotebookInput input) => ApiResponse<object>.Create(HttpContext, await pageService.SaveNotebookAsync(null, input));
    /// <summary>
    /// 重命名本人便签本
    /// </summary>
    /// <param name="id">便签本标识</param>
    /// <param name="input">名称及版本</param>
    /// <returns>保存结果</returns>
    [HttpPut("notebooks/{id:long}"), Permission("notebooks:update")]
    public async Task<ApiResponse<object>> UpdateNotebook(long id, NotebookInput input) => ApiResponse<object>.Create(HttpContext, await pageService.SaveNotebookAsync(id, input));
    /// <summary>
    /// 软删除本人空便签本
    /// </summary>
    /// <param name="id">便签本标识</param>
    /// <param name="version">原版本</param>
    /// <returns>删除结果</returns>
    [HttpDelete("notebooks/{id:long}"), Permission("notebooks:delete")]
    public async Task<ApiResponse<object>> DeleteNotebook(long id, [FromQuery] DateTime version) => ApiResponse<object>.Create(HttpContext, await pageService.DeleteNotebookAsync(id, version));
}
