// 页面路由 /personal/accounting/entries
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Controllers;
/// <summary>
/// 按独立记账页面和动作授权的 Web 及 App 入口
/// </summary>
/// <param name="service">记账业务</param>
[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/personal/accounting"), ResourcePermission("accounting")]
public sealed class AccountingEntriesController(AccountingService service) : ControllerBase
{
    /// <summary>
    /// 页面入口共用的业务服务
    /// </summary>
    private readonly AccountingService pageService = service;
    /// <summary>
    /// 按筛选分页及汇总
    /// </summary>
    /// <param name="query">统一筛选</param>
    /// <returns>业务结果</returns>
    [HttpGet, ResourceAction("read")]
    public async Task<ApiResponse<object>> List([FromQuery] AccountingQuery query) => ApiResponse<object>.Create(HttpContext, await pageService.ListAsync(query));
    /// <summary>
    /// 读取本人流水和私有附件
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <returns>业务结果</returns>
    [HttpGet("{id:long}"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Detail(long id) => ApiResponse<object>.Create(HttpContext, await pageService.DetailAsync(id));
    /// <summary>
    /// 读取录入所需名称和容量
    /// </summary>
    /// <returns>业务结果</returns>
    [HttpGet("context"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Context() => ApiResponse<object>.Create(HttpContext, await pageService.ContextAsync());
    /// <summary>
    /// 新增入口独立读取业务上下文 不要求额外的维护权限
    /// </summary>
    /// <returns>录入上下文</returns>
    [HttpGet("capture-context"), ResourceAction("create")]
    public async Task<ApiResponse<object>> CaptureContext() => ApiResponse<object>.Create(HttpContext, await pageService.ContextAsync(true));
    /// <summary>
    /// 新增 JSON 流水
    /// </summary>
    /// <param name="input">JSON 流水</param>
    /// <returns>业务结果</returns>
    [HttpPost, ResourceAction("create")]
    public async Task<ApiResponse<object>> Create(AccountingInput input) => ApiResponse<object>.Create(HttpContext, await pageService.SaveAsync(null, input));
    /// <summary>
    /// 按版本编辑 JSON 流水
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="input">JSON 流水</param>
    /// <returns>业务结果</returns>
    [HttpPut("{id:long}"), ResourceAction("update")]
    public async Task<ApiResponse<object>> Update(long id, AccountingInput input) => ApiResponse<object>.Create(HttpContext, await pageService.SaveAsync(id, input));
    /// <summary>
    /// 按版本软删除本人业务记录
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="version">读取时的 UTC 版本</param>
    /// <returns>业务结果</returns>
    [HttpDelete("entries/{id:long}"), Permission("accounting:delete")]
    public async Task<ApiResponse<object>> DeleteEntry(long id, DateTime version) {
        await pageService.DeleteAsync("entries", id, version);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 原子保存富文本与照片文件
    /// </summary>
    /// <param name="input">JSON 与附件</param>
    /// <param name="token">取消令牌</param>
    /// <returns>业务结果</returns>
    [HttpPost("capture"), ResourceAction("create"), RequestFormLimits(ValueLengthLimit = int.MaxValue)]
    public async Task<ApiResponse<object>> Capture([FromForm] AccountingCaptureInput input, CancellationToken token) => ApiResponse<object>.Create(HttpContext, await pageService.CaptureAsync(null, input, token));
    /// <summary>
    /// 原子保存富文本与照片文件
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="input">JSON 与附件</param>
    /// <param name="token">取消令牌</param>
    /// <returns>业务结果</returns>
    [HttpPut("capture/{id:long}"), ResourceAction("update"), RequestFormLimits(ValueLengthLimit = int.MaxValue)]
    public async Task<ApiResponse<object>> EditCapture(long id, [FromForm] AccountingCaptureInput input, CancellationToken token) => ApiResponse<object>.Create(HttpContext, await pageService.CaptureAsync(id, input, token));
    /// <summary>
    /// 校验本人归属后下载附件
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="token">取消令牌</param>
    /// <returns>业务结果</returns>
    [HttpGet("attachments/{id:long}"), ResourceAction("read")]
    public async Task<IActionResult> Attachment(long id, CancellationToken token) {
        var file = await pageService.DownloadAsync(id, token);
        Response.Headers.CacheControl = "no-store"; Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Stream, "application/octet-stream", file.Name, enableRangeProcessing: true);
    }
    /// <summary>
    /// 原子导入工作簿
    /// </summary>
    /// <param name="file">xlsx 文件</param>
    /// <returns>业务结果</returns>
    [HttpPost("import"), ResourceAction("import")]
    public async Task<ApiResponse<object>> Import(IFormFile file) => ApiResponse<object>.Create(HttpContext, await pageService.ImportAsync(file));
    /// <summary>
    /// 导出工作簿或空模板
    /// </summary>
    /// <param name="query">统一筛选</param>
    /// <returns>业务结果</returns>
    [HttpGet("export"), ResourceAction("export")]
    public async Task<IActionResult> Export([FromQuery] AccountingQuery query) => File(await pageService.ExportAsync(query), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ApiMessages.Text("个人记账") + ".xlsx");
    /// <summary>
    /// 导出工作簿或空模板
    /// </summary>
    /// <returns>业务结果</returns>
    [HttpGet("import-template"), ResourceAction("import")]
    public async Task<IActionResult> Template() => File(await pageService.ExportAsync(new AccountingQuery(), true), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ApiMessages.Text("{0}导入模板.xlsx", [ApiMessages.Text("个人记账")]));
    /// <summary>
    /// 标准列表的公开字段定义
    /// </summary>
    /// <returns>查询白名单</returns>
    [HttpGet("fields"), Permission("accounting:read")]
    public ApiResponse<object> EntryFields() => ApiResponse<object>.Create(HttpContext, AccountingFields.Entries);
    /// <summary>
    /// 在已获权的记账动作中新增分类
    /// </summary>
    /// <param name="input">新分类及大类</param>
    /// <returns>新分类</returns>
    [HttpPost("capture/categories"), ResourceAction("create")]
    public async Task<ApiResponse<object>> CreateCaptureCategory(AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await pageService.CaptureCategoryAsync(input));
    /// <summary>
    /// 在已获权的记账动作中新增分类
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="input">新分类及大类</param>
    /// <returns>新分类</returns>
    [HttpPost("capture/{id:long}/categories"), ResourceAction("update")]
    public async Task<ApiResponse<object>> EditCaptureCategory(long id, AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await pageService.CaptureCategoryAsync(input, id));
    /// <summary>
    /// 确认快捷模板并按当前时间记账
    /// </summary>
    /// <param name="id">业务参数</param>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPost("quick/{id:long}"), ResourceAction("create")]
    public async Task<ApiResponse<object>> Quick(long id, AccountingQuickInput input) => ApiResponse<object>.Create(HttpContext, await pageService.QuickAsync(id, input));
    /// <summary>
    /// 创建录入所需账户
    /// </summary>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPost("capture/accounts"), ResourceAction("create")]
    public async Task<ApiResponse<object>> CaptureAccount(AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await pageService.CaptureAccountAsync(input));
    /// <summary>
    /// 在本人已有流水的编辑动作中创建所需账户
    /// </summary>
    /// <param name="id">本人流水</param>
    /// <param name="input">账户名称</param>
    /// <returns>本人账户</returns>
    [HttpPost("capture/{id:long}/accounts"), ResourceAction("update")]
    public async Task<ApiResponse<object>> EditCaptureAccount(long id, AccountingSettingInput input)
    {
        return ApiResponse<object>.Create(HttpContext, await pageService.CaptureAccountAsync(input, id));
    }
    /// <summary>
    /// 已获权编辑动作读取当前流水所需录入数据
    /// </summary>
    /// <param name="id">本人流水</param>
    /// <returns>录入上下文</returns>
    [HttpGet("capture-context/{id:long}"), ResourceAction("update")]
    public async Task<ApiResponse<object>> EditCaptureContext(long id) => ApiResponse<object>.Create(HttpContext, await pageService.ContextAsync(true, id));
}
