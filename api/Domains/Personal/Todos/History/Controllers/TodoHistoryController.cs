using API.Domains.Personal.Todos.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Todos.Controllers;
/// <summary>待办历史 HTTP 接口</summary>
/// <param name="service">业务服务。</param>
[PersistentAccountCommands, ApiController, Authorize, Route("api/personal/todos/history"), ResourcePermission("todos-history")]
public sealed class TodoHistoryController(TodosService service) : ControllerBase
{
    /// <summary>待办历史：读取列表字段定义。</summary>
    /// <returns>操作结果。</returns>
    [HttpGet("fields"), ResourceAction("read")] public ApiResponse<object> Fields() => ApiResponse<object>.Create(HttpContext, API.Domains.Personal.Todos.Repositories.TodosRepository.HistoryFields);
    /// <summary>待办历史：读取列表。</summary>
    /// <param name="page">页码。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="filters">筛选条件。</param>
    /// <param name="overdueCompleted">只查询超过截止时间完成的记录。</param>
    /// <returns>操作结果。</returns>
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List(int page = 1, int pageSize = 20, string? filters = null, bool overdueCompleted = false) => ApiResponse<object>.Create(HttpContext, await service.History(page, pageSize, filters, overdueCompleted));
    /// <summary>待办历史：读取详情。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    [HttpGet("{id:long}"), ResourceAction("read")] public async Task<ApiResponse<object>> Detail(long id) => ApiResponse<object>.Create(HttpContext, await service.HistoryDetail(id));
}
