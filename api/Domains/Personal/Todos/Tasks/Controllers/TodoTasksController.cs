using API.Domains.Personal.Todos.Services;
using API.Domains.Personal.Todos.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Todos.Controllers;
/// <summary>待办任务 HTTP 接口</summary>
/// <param name="service">业务服务。</param>
[PersistentAccountCommands, ApiController, Authorize, Route("api/personal/todos/tasks"), ResourcePermission("todos-tasks")]
public sealed class TodoTasksController(TodosService service) : ControllerBase
{
    /// <summary>待办任务：读取列表字段定义。</summary>
    /// <returns>操作结果。</returns>
    [HttpGet("fields"), ResourceAction("read")] public ApiResponse<object> Fields() => ApiResponse<object>.Create(HttpContext, API.Domains.Personal.Todos.Repositories.TodosRepository.TaskFields);
    /// <summary>待办任务：读取列表。</summary>
    /// <param name="query">查询条件。</param>
    /// <returns>操作结果。</returns>
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List([FromQuery] TodoQuery query) => ApiResponse<object>.Create(HttpContext, await service.Tasks(query));
    /// <summary>待办任务：读取待办清单下拉选项。</summary>
    /// <returns>操作结果。</returns>
    [HttpGet("list-options"), ResourceAction("read")] public async Task<ApiResponse<object>> ListOptions() => ApiResponse<object>.Create(HttpContext, await service.Lists());
    /// <summary>待办任务：读取详情。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    [HttpGet("{id:long}"), ResourceAction("read")] public async Task<ApiResponse<object>> Detail(long id) => ApiResponse<object>.Create(HttpContext, await service.Detail(id));
    /// <summary>待办任务：创建记录。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost, ResourceAction("create")] public async Task<ApiResponse<object>> Create(TodoTaskInput input) => ApiResponse<object>.Create(HttpContext, await service.Save(0, input));
    /// <summary>待办任务：保存数据。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPut("{id:long}"), ResourceAction("update")] public async Task<ApiResponse<object>> Save(long id, TodoTaskInput input) => ApiResponse<object>.Create(HttpContext, await service.Save(id, input));
    [HttpPost("capture"), Consumes("multipart/form-data"), ResourceAction("create")]
    public async Task<ApiResponse<object>> CreateWithAttachments([FromForm] TodoAttachmentInput input, CancellationToken token) =>
        ApiResponse<object>.Create(HttpContext, await service.SaveWithAttachments(0, input, token));

    [HttpPut("{id:long}/capture"), Consumes("multipart/form-data"), ResourceAction("update")]
    public async Task<ApiResponse<object>> SaveWithAttachments(long id, [FromForm] TodoAttachmentInput input, CancellationToken token) =>
        ApiResponse<object>.Create(HttpContext, await service.SaveWithAttachments(id, input, token));

    [HttpGet("{id:long}/attachments/{attachmentId:long}"), ResourceAction("read")]
    public async Task<IActionResult> Attachment(long id, long attachmentId, CancellationToken token)
    {
        var file = await service.DownloadAttachment(id, attachmentId, token);
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Stream, "application/octet-stream", file.Name, enableRangeProcessing: true);
    }

    // 动作权限由服务按动作独立判断 查询权限不能替代完成 重开 删除等按钮授权
    /// <summary>待办任务：执行待办状态变更。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/action"), ResourceAction("read")] public async Task<ApiResponse<object>> Action(long id, TodoActionInput input) => ApiResponse<object>.Create(HttpContext, await service.Action(id, input));
    /// <summary>待办任务：分页读取提醒。</summary>
    /// <param name="page">页码。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <returns>操作结果。</returns>
    [HttpGet("reminders"), ResourceAction("reminders")] public async Task<ApiResponse<object>> Reminders(int page = 1, int pageSize = 20) => ApiResponse<object>.Create(HttpContext, await service.Reminders(page, pageSize));
    /// <summary>待办任务：标记消息或提醒为已读。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("reminders/{id:long}/read"), ResourceAction("reminders")] public async Task<ApiResponse<object>> Read(long id) => ApiResponse<object>.Create(HttpContext, await service.ReadReminder(id));
}
