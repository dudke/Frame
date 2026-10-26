using API.Domains.Personal.Todos.Services;
using API.Domains.Personal.Todos.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Todos.Controllers;
[PersistentAccountCommands, ApiController, Authorize, Route("api/personal/todos/tasks"), ResourcePermission("todos-tasks")]
public sealed class TodoTasksController(TodosService service) : ControllerBase
{
    [HttpGet("fields"), ResourceAction("read")] public ApiResponse<object> Fields() => ApiResponse<object>.Create(HttpContext, API.Domains.Personal.Todos.Repositories.TodosRepository.TaskFields);
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List([FromQuery] TodoQuery query) => ApiResponse<object>.Create(HttpContext, await service.Tasks(query));
    [HttpGet("list-options"), ResourceAction("read")] public async Task<ApiResponse<object>> ListOptions() => ApiResponse<object>.Create(HttpContext, await service.Lists());
    [HttpGet("{id:long}"), ResourceAction("read")] public async Task<ApiResponse<object>> Detail(long id) => ApiResponse<object>.Create(HttpContext, await service.Detail(id));
    [HttpPost, ResourceAction("create")] public async Task<ApiResponse<object>> Create(TodoTaskInput input) => ApiResponse<object>.Create(HttpContext, await service.Save(0, input));
    [HttpPut("{id:long}"), ResourceAction("update")] public async Task<ApiResponse<object>> Save(long id, TodoTaskInput input) => ApiResponse<object>.Create(HttpContext, await service.Save(id, input));
    // 动作权限由服务按动作独立判断；查询权限不能替代完成、重开、删除等按钮授权。
    [HttpPost("{id:long}/action"), ResourceAction("read")] public async Task<ApiResponse<object>> Action(long id, TodoActionInput input) => ApiResponse<object>.Create(HttpContext, await service.Action(id, input));
    [HttpGet("reminders"), ResourceAction("reminders")] public async Task<ApiResponse<object>> Reminders(int page = 1, int pageSize = 20) => ApiResponse<object>.Create(HttpContext, await service.Reminders(page, pageSize));
    [HttpPost("reminders/{id:long}/read"), ResourceAction("reminders")] public async Task<ApiResponse<object>> Read(long id) => ApiResponse<object>.Create(HttpContext, await service.ReadReminder(id));
}
