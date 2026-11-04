using API.Domains.Personal.Todos.Services;
using API.Domains.Personal.Todos.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Todos.Controllers;
/// <summary>待办清单 HTTP 接口</summary>
/// <param name="service">业务服务。</param>
[PersistentAccountCommands, ApiController, Authorize, Route("api/personal/todos/lists"), ResourcePermission("todos-lists")]
public sealed class TodoListsController(TodosService service) : ControllerBase
{
    /// <summary>待办清单：读取列表字段定义。</summary>
    /// <returns>操作结果。</returns>
    [HttpGet("fields"), ResourceAction("read")] public ApiResponse<object> Fields() => ApiResponse<object>.Create(HttpContext, API.Domains.Personal.Todos.Repositories.TodosRepository.ListFields);
    /// <summary>待办清单：读取列表。</summary>
    /// <returns>操作结果。</returns>
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List() => ApiResponse<object>.Create(HttpContext, await service.Lists());
    /// <summary>待办清单：分页查询。</summary>
    /// <param name="page">页码。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="filters">筛选条件。</param>
    /// <returns>操作结果。</returns>
    [HttpGet("page"), ResourceAction("read")] public async Task<ApiResponse<object>> Page(int page=1,int pageSize=20,string? filters=null) => ApiResponse<object>.Create(HttpContext,await service.ListPage(page,pageSize,filters));
    /// <summary>待办清单：创建记录。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost, ResourceAction("create")] public async Task<ApiResponse<object>> Create(TodoListInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveList(0, input));
    /// <summary>待办清单：保存数据。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPut("{id:long}"), ResourceAction("update")] public async Task<ApiResponse<object>> Save(long id, TodoListInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveList(id, input));
    /// <summary>待办清单：删除记录。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/delete"), ResourceAction("delete")] public async Task<ApiResponse<object>> Delete(long id, TodoListDelete input) => ApiResponse<object>.Create(HttpContext, await service.DeleteList(id, input));
}
