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
[ApiController, Authorize, Route("api/accounting"), ResourcePermission("accounting")]
public sealed class AccountingController(AccountingService service) : ControllerBase
{
    /// <summary>
    /// 按筛选分页及汇总
    /// </summary>
    /// <param name="query">统一筛选</param>
    /// <returns>业务结果</returns>
    [HttpGet, ResourceAction("read")]
    public async Task<ApiResponse<object>> List([FromQuery] AccountingQuery query) => ApiResponse<object>.Create(HttpContext, await service.ListAsync(query));
    /// <summary>
    /// 读取本人流水和私有附件
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <returns>业务结果</returns>
    [HttpGet("{id:long}"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Detail(long id) => ApiResponse<object>.Create(HttpContext, await service.DetailAsync(id));
    /// <summary>
    /// 读取录入所需名称和容量
    /// </summary>
    /// <returns>业务结果</returns>
    [HttpGet("context"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Context() => ApiResponse<object>.Create(HttpContext, await service.ContextAsync());
    /// <summary>
    /// 新增入口独立读取业务上下文 不要求额外的维护权限
    /// </summary>
    /// <returns>录入上下文</returns>
    [HttpGet("capture-context"), ResourceAction("create")]
    public async Task<ApiResponse<object>> CaptureContext() => ApiResponse<object>.Create(HttpContext, await service.ContextAsync(true));
    /// <summary>
    /// 新增 JSON 流水
    /// </summary>
    /// <param name="input">JSON 流水</param>
    /// <returns>业务结果</returns>
    [HttpPost, ResourceAction("create")]
    public async Task<ApiResponse<object>> Create(AccountingInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveAsync(null, input));
    /// <summary>
    /// 按版本编辑 JSON 流水
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="input">JSON 流水</param>
    /// <returns>业务结果</returns>
    [HttpPut("{id:long}"), ResourceAction("update")]
    public async Task<ApiResponse<object>> Update(long id, AccountingInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveAsync(id, input));
    /// <summary>
    /// 读取独立页面工作区
    /// </summary>
    /// <param name="from">UTC 起点</param>
    /// <param name="until">UTC 终点</param>
    /// <returns>业务结果</returns>
    /// <param name="month">本地业务月份</param>
    [HttpGet("overview"), Permission("accounting-overview:read")]
    public async Task<ApiResponse<object>> Overview(string month, DateTime from, DateTime until) => ApiResponse<object>.Create(HttpContext, await service.WorkspaceAsync(from, until, month));
    /// <summary>
    /// 读取独立页面工作区
    /// </summary>
    /// <returns>业务结果</returns>
    /// <param name="query">标准查询分页</param>
    [HttpGet("accounts"), Permission("accounting-accounts:read")]
    public async Task<ApiResponse<object>> Accounts([FromQuery] PageQuery query) => ApiResponse<object>.Create(HttpContext, await service.AccountPageAsync(query));
    /// <summary>
    /// 新增本人账户或分类
    /// </summary>
    /// <param name="input">维护提交</param>
    /// <returns>业务结果</returns>
    [HttpPost("accounts"), Permission("accounting-accounts:create")]
    public async Task<ApiResponse<object>> CreateAccount(AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveSettingAsync("accounts", null, input));
    /// <summary>
    /// 按版本编辑本人账户或分类
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="input">维护提交</param>
    /// <returns>业务结果</returns>
    [HttpPut("accounts/{id:long}"), Permission("accounting-accounts:update")]
    public async Task<ApiResponse<object>> UpdateAccount(long id, AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveSettingAsync("accounts", id, input));
    /// <summary>
    /// 新增本人账户或分类
    /// </summary>
    /// <param name="input">维护提交</param>
    /// <returns>业务结果</returns>
    [HttpPost("categories"), Permission("accounting-categories:create")]
    public async Task<ApiResponse<object>> CreateCategory(AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveSettingAsync("categories", null, input));
    /// <summary>
    /// 按版本编辑本人账户或分类
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="input">维护提交</param>
    /// <returns>业务结果</returns>
    [HttpPut("categories/{id:long}"), Permission("accounting-categories:update")]
    public async Task<ApiResponse<object>> UpdateCategory(long id, AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveSettingAsync("categories", id, input));
    /// <summary>
    /// 按版本软删除本人业务记录
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="version">读取时的 UTC 版本</param>
    /// <returns>业务结果</returns>
    [HttpDelete("entries/{id:long}"), Permission("accounting:delete")]
    public async Task<ApiResponse<object>> DeleteEntry(long id, DateTime version) {
        await service.DeleteAsync("entries", id, version);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 按版本软删除本人业务记录
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="version">读取时的 UTC 版本</param>
    /// <returns>业务结果</returns>
    [HttpDelete("accounts/{id:long}"), Permission("accounting-accounts:delete")]
    public async Task<ApiResponse<object>> DeleteAccount(long id, DateTime version) {
        await service.DeleteAsync("accounts", id, version);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 按版本软删除本人业务记录
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="version">读取时的 UTC 版本</param>
    /// <returns>业务结果</returns>
    [HttpDelete("categories/{id:long}"), Permission("accounting-categories:delete")]
    public async Task<ApiResponse<object>> DeleteCategory(long id, DateTime version) {
        await service.DeleteAsync("categories", id, version);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 原子保存富文本与照片文件
    /// </summary>
    /// <param name="input">JSON 与附件</param>
    /// <param name="token">取消令牌</param>
    /// <returns>业务结果</returns>
    [HttpPost("capture"), ResourceAction("create"), RequestFormLimits(ValueLengthLimit = int.MaxValue)]
    public async Task<ApiResponse<object>> Capture([FromForm] AccountingCaptureInput input, CancellationToken token) => ApiResponse<object>.Create(HttpContext, await service.CaptureAsync(null, input, token));
    /// <summary>
    /// 原子保存富文本与照片文件
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="input">JSON 与附件</param>
    /// <param name="token">取消令牌</param>
    /// <returns>业务结果</returns>
    [HttpPut("capture/{id:long}"), ResourceAction("update"), RequestFormLimits(ValueLengthLimit = int.MaxValue)]
    public async Task<ApiResponse<object>> EditCapture(long id, [FromForm] AccountingCaptureInput input, CancellationToken token) => ApiResponse<object>.Create(HttpContext, await service.CaptureAsync(id, input, token));
    /// <summary>
    /// 校验本人归属后下载附件
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="token">取消令牌</param>
    /// <returns>业务结果</returns>
    [HttpGet("attachments/{id:long}"), ResourceAction("read")]
    public async Task<IActionResult> Attachment(long id, CancellationToken token) {
        var file = await service.DownloadAsync(id, token);
        Response.Headers.CacheControl = "no-store"; Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Stream, "application/octet-stream", file.Name, enableRangeProcessing: true);
    }
    /// <summary>
    /// 原子导入工作簿
    /// </summary>
    /// <param name="file">xlsx 文件</param>
    /// <returns>业务结果</returns>
    [HttpPost("import"), ResourceAction("import")]
    public async Task<ApiResponse<object>> Import(IFormFile file) => ApiResponse<object>.Create(HttpContext, await service.ImportAsync(file));
    /// <summary>
    /// 导出工作簿或空模板
    /// </summary>
    /// <param name="query">统一筛选</param>
    /// <returns>业务结果</returns>
    [HttpGet("export"), ResourceAction("export")]
    public async Task<IActionResult> Export([FromQuery] AccountingQuery query) => File(await service.ExportAsync(query), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ApiMessages.Text("个人记账") + ".xlsx");
    /// <summary>
    /// 导出工作簿或空模板
    /// </summary>
    /// <returns>业务结果</returns>
    [HttpGet("import-template"), ResourceAction("import")]
    public async Task<IActionResult> Template() => File(await service.ExportAsync(new AccountingQuery(), true), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ApiMessages.Text("{0}导入模板.xlsx", [ApiMessages.Text("个人记账")]));
    /// <summary>
    /// 标准列表的公开字段定义
    /// </summary>
    /// <returns>查询白名单</returns>
    [HttpGet("fields"), Permission("accounting:read")]
    public ApiResponse<object> EntryFields() => ApiResponse<object>.Create(HttpContext, AccountingFields.Entries);
    /// <summary>
    /// 标准列表的公开字段定义
    /// </summary>
    /// <returns>查询白名单</returns>
    [HttpGet("accounts/fields"), Permission("accounting-accounts:read")]
    public ApiResponse<object> AccountFields() => ApiResponse<object>.Create(HttpContext, AccountingFields.Accounts);
    /// <summary>
    /// 读取本人维护记录
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>维护详情</returns>
    [HttpGet("accounts/{id:long}"), Permission("accounting-accounts:read")]
    public async Task<ApiResponse<object>> AccountDetail(long id) => ApiResponse<object>.Create(HttpContext, await service.AccountDetailAsync(id));
    /// <summary>
    /// 在已获权的记账动作中新增分类
    /// </summary>
    /// <param name="input">新分类及大类</param>
    /// <returns>新分类</returns>
    [HttpPost("capture/categories"), ResourceAction("create")]
    public async Task<ApiResponse<object>> CreateCaptureCategory(AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await service.CaptureCategoryAsync(input));
    /// <summary>
    /// 在已获权的记账动作中新增分类
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="input">新分类及大类</param>
    /// <returns>新分类</returns>
    [HttpPost("capture/{id:long}/categories"), ResourceAction("update")]
    public async Task<ApiResponse<object>> EditCaptureCategory(long id, AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await service.CaptureCategoryAsync(input, id));
    /// <summary>
    /// 读取快捷模板配置
    /// </summary>
    /// <returns>本人业务结果</returns>
    [HttpGet("templates"), Permission("accounting-templates:read")]
    public async Task<ApiResponse<object>> Templates() => ApiResponse<object>.Create(HttpContext, await service.TemplatesAsync("entry"));
    /// <summary>
    /// 新增快捷模板
    /// </summary>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPost("templates"), Permission("accounting-templates:create")]
    public async Task<ApiResponse<object>> CreateTemplate(AccountingTemplateInput input) { input.Type = "entry"; return ApiResponse<object>.Create(HttpContext, await service.SaveTemplateAsync(null, input)); }
    /// <summary>
    /// 编辑快捷模板
    /// </summary>
    /// <param name="id">业务参数</param>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPut("templates/{id:long}"), Permission("accounting-templates:update")]
    public async Task<ApiResponse<object>> UpdateTemplate(long id, AccountingTemplateInput input) { input.Type = "entry"; return ApiResponse<object>.Create(HttpContext, await service.SaveTemplateAsync(id, input)); }
    /// <summary>
    /// 确认快捷模板并按当前时间记账
    /// </summary>
    /// <param name="id">业务参数</param>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPost("quick/{id:long}"), ResourceAction("create")]
    public async Task<ApiResponse<object>> Quick(long id, AccountingQuickInput input) => ApiResponse<object>.Create(HttpContext, await service.QuickAsync(id, input));
    /// <summary>
    /// 创建录入所需账户
    /// </summary>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPost("capture/accounts"), ResourceAction("create")]
    public async Task<ApiResponse<object>> CaptureAccount(AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await service.CaptureAccountAsync(input));
    /// <summary>
    /// 读取分类树及月度预算
    /// </summary>
    /// <param name="month">业务参数</param>
    /// <param name="from">业务参数</param>
    /// <param name="until">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpGet("budgets"), Permission("accounting-categories:read")]
    public async Task<ApiResponse<object>> Budget(string month, DateTime from, DateTime until) => ApiResponse<object>.Create(HttpContext, await service.BudgetAsync(month, from, until));
    /// <summary>
    /// 保存月度预算历史快照
    /// </summary>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPost("budgets"), Permission("accounting-categories:update")]
    public async Task<ApiResponse<object>> SaveBudget(AccountingBudgetInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveBudgetAsync(input));
    /// <summary>
    /// 读取预算历史
    /// </summary>
    /// <param name="query">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpGet("budgets/history"), Permission("accounting-categories:read")]
    public async Task<ApiResponse<object>> BudgetHistory([FromQuery] PageQuery query) => ApiResponse<object>.Create(HttpContext, await service.BudgetHistoryAsync(query));
    /// <summary>
    /// 读取预算模板
    /// </summary>
    /// <returns>本人业务结果</returns>
    [HttpGet("budget-templates"), Permission("accounting-categories:read")]
    public async Task<ApiResponse<object>> BudgetTemplates() => ApiResponse<object>.Create(HttpContext, await service.TemplatesAsync("budget"));
    /// <summary>
    /// 保存当前预算为模板
    /// </summary>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPost("budget-templates"), Permission("accounting-categories:update")]
    public async Task<ApiResponse<object>> SaveBudgetTemplate(AccountingTemplateInput input) { input.Type = "budget"; return ApiResponse<object>.Create(HttpContext, await service.SaveTemplateAsync(null, input)); }
    /// <summary>
    /// 软删除本人模板 保留已生成的业务数据
    /// </summary>
    /// <param name="id">模板标识</param>
    /// <param name="version">并发版本</param>
    /// <returns>业务结果</returns>
    [HttpDelete("templates/{id:long}"), Permission("accounting-templates:delete")]
    public async Task<ApiResponse<object>> DeleteTemplate(long id, DateTime version)
    {
        await service.DeleteTemplateAsync(id, version, "entry");
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 软删除本人模板 保留已生成的业务数据
    /// </summary>
    /// <param name="id">模板标识</param>
    /// <param name="version">并发版本</param>
    /// <returns>业务结果</returns>
    [HttpDelete("budget-templates/{id:long}"), Permission("accounting-categories:update")]
    public async Task<ApiResponse<object>> DeleteBudgetTemplate(long id, DateTime version)
    {
        await service.DeleteTemplateAsync(id, version, "budget");
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 模板标准查询字段
    /// </summary>
    /// <returns>公开元数据</returns>
    [HttpGet("templates/fields"), Permission("accounting-templates:read")]
    public ApiResponse<object> TemplateFields() => ApiResponse<object>.Create(HttpContext, AccountingFields.Templates);
    /// <summary>
    /// 模板标准查询分页
    /// </summary>
    /// <param name="query">标准查询</param>
    /// <returns>分页配置</returns>
    [HttpGet("templates/page"), Permission("accounting-templates:read")]
    public async Task<ApiResponse<object>> TemplatePage([FromQuery] PageQuery query) => ApiResponse<object>.Create(HttpContext, await service.TemplatePageAsync(query));
    /// <summary>
    /// 读取本人快捷模板
    /// </summary>
    /// <param name="id">模板标识</param>
    /// <returns>配置详情</returns>
    [HttpGet("templates/{id:long}"), Permission("accounting-templates:read")]
    public async Task<ApiResponse<object>> TemplateDetail(long id) => ApiResponse<object>.Create(HttpContext, await service.TemplateDetailAsync(id));
    /// <summary>
    /// 模板配置只获取录入所需本人名称
    /// </summary>
    /// <returns>本人分类与账户</returns>
    [HttpGet("templates/context"), Permission("accounting-templates:read")]
    public async Task<ApiResponse<object>> TemplateContext() => ApiResponse<object>.Create(HttpContext, await service.ContextAsync());
    /// <summary>
    /// 在本人已有流水的编辑动作中创建所需账户
    /// </summary>
    /// <param name="id">本人流水</param>
    /// <param name="input">账户名称</param>
    /// <returns>本人账户</returns>
    [HttpPost("capture/{id:long}/accounts"), ResourceAction("update")]
    public async Task<ApiResponse<object>> EditCaptureAccount(long id, AccountingSettingInput input)
    {
        return ApiResponse<object>.Create(HttpContext, await service.CaptureAccountAsync(input, id));
    }
    /// <summary>
    /// 汇率维护标准查询字段
    /// </summary>
    /// <returns>字段白名单</returns>
    [HttpGet("currencies/fields"), Permission("accounting-currencies:read")]
    public ApiResponse<object> CurrencyFields() => ApiResponse<object>.Create(HttpContext, AccountingFields.Currencies);
    /// <summary>
    /// 分页读取本人汇率表
    /// </summary>
    /// <param name="query">标准查询</param>
    /// <returns>本人汇率</returns>
    [HttpGet("currencies"), Permission("accounting-currencies:read")]
    public async Task<ApiResponse<object>> Currencies([FromQuery] PageQuery query) => ApiResponse<object>.Create(HttpContext, await service.CurrencyPageAsync(query));
    /// <summary>
    /// 读取本人汇率配置
    /// </summary>
    /// <param name="id">本人汇率</param>
    /// <returns>配置详情</returns>
    [HttpGet("currencies/{id:long}"), Permission("accounting-currencies:read")]
    public async Task<ApiResponse<object>> Currency(long id) => ApiResponse<object>.Create(HttpContext, await service.CurrencyDetailAsync(id));
    /// <summary>
    /// 新增本人币种与汇率
    /// </summary>
    /// <param name="input">币种配置</param>
    /// <returns>新增结果</returns>
    [HttpPost("currencies"), Permission("accounting-currencies:create")]
    public async Task<ApiResponse<object>> CreateCurrency(AccountingCurrencyCreateInput input) => ApiResponse<object>.Create(HttpContext, await service.CreateCurrencyAsync(input));
    /// <summary>
    /// 按版本编辑本人汇率
    /// </summary>
    /// <param name="id">本人汇率</param>
    /// <param name="input">配置修改</param>
    /// <returns>保存结果</returns>
    [HttpPut("currencies/{id:long}"), Permission("accounting-currencies:update")]
    public async Task<ApiResponse<object>> UpdateCurrency(long id, AccountingCurrencyInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveCurrencyAsync(id, input));
    /// <summary>
    /// 已获权编辑动作读取当前流水所需录入数据
    /// </summary>
    /// <param name="id">本人流水</param>
    /// <returns>录入上下文</returns>
    [HttpGet("capture-context/{id:long}"), ResourceAction("update")]
    public async Task<ApiResponse<object>> EditCaptureContext(long id) => ApiResponse<object>.Create(HttpContext, await service.ContextAsync(true, id));
}
