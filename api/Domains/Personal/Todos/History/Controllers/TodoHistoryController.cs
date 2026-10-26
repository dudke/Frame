using API.Domains.Personal.Todos.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Todos.Controllers;
[PersistentAccountCommands, ApiController, Authorize, Route("api/personal/todos/history"), ResourcePermission("todos-history")]
public sealed class TodoHistoryController(TodosService service) : ControllerBase
{
    [HttpGet("fields"), ResourceAction("read")] public ApiResponse<object> Fields() => ApiResponse<object>.Create(HttpContext, API.Domains.Personal.Todos.Repositories.TodosRepository.HistoryFields);
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List(int page = 1, int pageSize = 20, string? filters = null) => ApiResponse<object>.Create(HttpContext, await service.History(page, pageSize, filters));
    [HttpGet("{id:long}"), ResourceAction("read")] public async Task<ApiResponse<object>> Detail(long id) => ApiResponse<object>.Create(HttpContext, await service.HistoryDetail(id));
}
