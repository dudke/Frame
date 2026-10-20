using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Controllers;

/// <summary>
/// 个人便签与业务附件入口 无通用文件维护权限要求
/// </summary>
/// <param name="service">便签业务服务</param>
[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/notes"), ResourcePermission("notes")]
public sealed class NotesController(NoteService service) : ControllerBase
{
    /// <summary>
    /// 按列表筛选导出本人全部匹配便签和附件 不受分页限制
    /// </summary>
    /// <param name="query">当前筛选及排序</param>
    /// <param name="token">取消令牌</param>
    /// <returns>便签工作簿</returns>
    [HttpGet("export"), ResourceAction("export")]
    public async Task<IActionResult> Export([FromQuery] NoteQuery query, CancellationToken token)
        => File(await service.ExportAsync(query, token), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ApiMessages.Text("每日便签") + ".xlsx");

    /// <summary>
    /// 下载便签正文与附件附表的空导入模板
    /// </summary>
    /// <param name="token">取消令牌</param>
    /// <returns>便签导入模板</returns>
    [HttpGet("import-template"), ResourceAction("import")]
    public async Task<IActionResult> Template(CancellationToken token)
        => File(await service.ExportAsync(new NoteQuery(), token, true), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ApiMessages.Text("{0}导入模板.xlsx", [ApiMessages.Text("每日便签")]));

    /// <summary>
    /// 导入备份内容 重复记录跳过且不覆盖原数据
    /// </summary>
    /// <param name="file">备份文件</param>
    /// <param name="token">取消令牌</param>
    /// <param name="notebookId">导入目标便签本 零为默认本</param>
    /// <returns>新增和跳过条数</returns>
    [HttpPost("import"), ResourceAction("import")]
    public async Task<ApiResponse<object>> Import(IFormFile file, CancellationToken token, [FromQuery] long notebookId = 0)
        => ApiResponse<object>.Create(HttpContext, await service.ImportAsync(file, token, notebookId));

    /// <summary>
    /// 查询本人便签本和数量
    /// </summary>
    /// <returns>便签本集合</returns>
    [HttpGet("notebooks"), Permission("notebooks:read")]
    public async Task<ApiResponse<object>> Notebooks() => ApiResponse<object>.Create(HttpContext, await service.NotebooksAsync());

    /// <summary>
    /// 创建本人便签本
    /// </summary>
    /// <param name="input">名称</param>
    /// <returns>保存结果</returns>
    [HttpPost("notebooks"), Permission("notebooks:create")]
    public async Task<ApiResponse<object>> CreateNotebook(NotebookInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveNotebookAsync(null, input));

    /// <summary>
    /// 重命名本人便签本
    /// </summary>
    /// <param name="id">便签本标识</param>
    /// <param name="input">名称及版本</param>
    /// <returns>保存结果</returns>
    [HttpPut("notebooks/{id:long}"), Permission("notebooks:update")]
    public async Task<ApiResponse<object>> UpdateNotebook(long id, NotebookInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveNotebookAsync(id, input));

    /// <summary>
    /// 软删除本人空便签本
    /// </summary>
    /// <param name="id">便签本标识</param>
    /// <param name="version">原版本</param>
    /// <returns>删除结果</returns>
    [HttpDelete("notebooks/{id:long}"), Permission("notebooks:delete")]
    public async Task<ApiResponse<object>> DeleteNotebook(long id, [FromQuery] DateTime version) => ApiResponse<object>.Create(HttpContext, await service.DeleteNotebookAsync(id, version));

    /// <summary>
    /// 移动本人便签到目标便签本
    /// </summary>
    /// <param name="id">便签标识</param>
    /// <param name="input">目标及版本</param>
    /// <returns>移动结果</returns>
    [HttpPut("{id:long}/notebook"), ResourceAction("move")]
    public async Task<ApiResponse<object>> Move(long id, NoteMoveInput input) => ApiResponse<object>.Create(HttpContext, await service.MoveAsync(id, input));

    /// <summary>
    /// 查询本人便签的业务历史 包括已删除便签
    /// </summary>
    /// <param name="query">历史筛选</param>
    /// <returns>分页摘要</returns>
    [HttpGet("history"), Permission("note-history:read")]
    public async Task<ApiResponse<object>> History([FromQuery] NoteHistoryQuery query) => ApiResponse<object>.Create(HttpContext, await service.HistoryAsync(query));

    /// <summary>
    /// 读取本人历史版本的完整正文
    /// </summary>
    /// <param name="id">历史标识</param>
    /// <returns>只读历史快照</returns>
    [HttpGet("history/{id:long}"), Permission("note-history:read")]
    public async Task<ApiResponse<object>> HistoryDetail(long id) => ApiResponse<object>.Create(HttpContext, await service.HistoryDetailAsync(id));

    /// <summary>
    /// 分页查询本人便签
    /// </summary>
    /// <param name="query">筛选条件</param>
    /// <returns>便签摘要分页</returns>
    [HttpGet, ResourceAction("read")]
    public async Task<ApiResponse<object>> List([FromQuery] NoteQuery query) => ApiResponse<object>.Create(HttpContext, await service.ListAsync(query));

    /// <summary>
    /// 读取本人完整正文与附件
    /// </summary>
    /// <param name="id">便签标识</param>
    /// <returns>完整便签</returns>
    [HttpGet("{id:long}"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Detail(long id) => ApiResponse<object>.Create(HttpContext, await service.DetailAsync(id));

    /// <summary>
    /// 读取本人标签与上传配置
    /// </summary>
    /// <param name="notebookId">当前便签本 空值表示全部</param>
    /// <returns>筛选选项</returns>
    [HttpGet("options"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Options([FromQuery] long? notebookId) => ApiResponse<object>.Create(HttpContext, await service.OptionsAsync(notebookId));

    /// <summary>
    /// 新建便签与私有附件 正文不设业务字数上限
    /// </summary>
    /// <param name="input">便签和附件</param>
    /// <param name="token">取消令牌</param>
    /// <returns>保存结果</returns>
    [HttpPost, ResourceAction("create"), RequestFormLimits(ValueLengthLimit = int.MaxValue)]
    public async Task<ApiResponse<object>> Create([FromForm] NoteInput input, CancellationToken token)
        => ApiResponse<object>.Create(HttpContext, await service.SaveAsync(null, input, token));

    /// <summary>
    /// 修改便签与附件 版本冲突时拒绝覆盖
    /// </summary>
    /// <param name="id">便签标识</param>
    /// <param name="input">新内容与保留附件</param>
    /// <param name="token">取消令牌</param>
    /// <returns>保存结果</returns>
    [HttpPut("{id:long}"), ResourceAction("update"), RequestFormLimits(ValueLengthLimit = int.MaxValue)]
    public async Task<ApiResponse<object>> Update(long id, [FromForm] NoteInput input, CancellationToken token)
        => ApiResponse<object>.Create(HttpContext, await service.SaveAsync(id, input, token));

    /// <summary>
    /// 按版本删除本人便签
    /// </summary>
    /// <param name="id">便签标识</param>
    /// <param name="version">原版本时间</param>
    /// <returns>删除结果</returns>
    [HttpDelete("{id:long}"), ResourceAction("delete")]
    public async Task<ApiResponse<object>> Delete(long id, [FromQuery] DateTime version)
    {
        await service.DeleteAsync(id, version);
        return ApiResponse<object>.Create(HttpContext, null);
    }

    /// <summary>
    /// 下载本人附件 前端取得 Blob 后按白名单类型预览
    /// </summary>
    /// <param name="id">附件标识</param>
    /// <param name="token">取消令牌</param>
    /// <returns>强制附件下载的文件流</returns>
    [HttpGet("attachments/{id:long}"), ResourceAction("read")]
    public async Task<IActionResult> Attachment(long id, CancellationToken token)
    {
        var file = await service.DownloadAsync(id, token);
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Stream, "application/octet-stream", file.Name, enableRangeProcessing: true);
    }
}
