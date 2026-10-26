using API.Domains.Personal.Todos.Services;
using API.Domains.Personal.Todos.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Todos.Controllers;
[PersistentAccountCommands, ApiController, Authorize, Route("api/personal/todos/lists"), ResourcePermission("todos-lists")]
public sealed class TodoListsController(TodosService service) : ControllerBase
{
    [HttpGet("fields"), ResourceAction("read")] public ApiResponse<object> Fields() => ApiResponse<object>.Create(HttpContext, API.Domains.Personal.Todos.Repositories.TodosRepository.ListFields);
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List() => ApiResponse<object>.Create(HttpContext, await service.Lists());
    [HttpGet("page"), ResourceAction("read")] public async Task<ApiResponse<object>> Page(int page=1,int pageSize=20,string? filters=null) => ApiResponse<object>.Create(HttpContext,await service.ListPage(page,pageSize,filters));
    [HttpPost, ResourceAction("create")] public async Task<ApiResponse<object>> Create(TodoListInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveList(0, input));
    [HttpPut("{id:long}"), ResourceAction("update")] public async Task<ApiResponse<object>> Save(long id, TodoListInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveList(id, input));
    [HttpPost("{id:long}/delete"), ResourceAction("delete")] public async Task<ApiResponse<object>> Delete(long id, TodoListDelete input) => ApiResponse<object>.Create(HttpContext, await service.DeleteList(id, input));
}
