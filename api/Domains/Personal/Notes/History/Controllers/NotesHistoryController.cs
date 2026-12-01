// 页面路由 /personal/notes/history
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Controllers;

/// <summary>
/// 便签历史页面接口 保留独立授权并复用所属功能业务服务
/// </summary>
/// <param name="pageService">所属功能共用业务服务</param>
[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/personal/notes"), ResourcePermission("notes")]
public sealed class NotesHistoryController(NotesService pageService) : ControllerBase
{
    /// <summary>
    /// 查询本人便签的业务历史 包括已删除便签
    /// </summary>
    /// <param name="query">历史筛选</param>
    /// <returns>分页摘要</returns>
    [HttpGet("history"), Permission("note-history:read")]
    public async Task<ApiResponse<object>> History([FromQuery] NoteHistoryQuery query) => ApiResponse<object>.Create(HttpContext, await pageService.HistoryAsync(query));
    /// <summary>
    /// 读取本人历史版本的完整正文
    /// </summary>
    /// <param name="id">历史标识</param>
    /// <returns>只读历史快照</returns>
    [HttpGet("history/{id:long}"), Permission("note-history:read")]
    public async Task<ApiResponse<object>> HistoryDetail(long id, [FromQuery] bool changes = false) => ApiResponse<object>.Create(HttpContext, await pageService.HistoryDetailAsync(id, changes));
}
