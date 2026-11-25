// 页面路由 /personal/accounting/categories
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Controllers;
/// <summary>
/// 分类与预算页面接口 保留独立授权并复用所属功能业务服务
/// </summary>
/// <param name="pageService">所属功能共用业务服务</param>
[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/personal/accounting"), ResourcePermission("accounting")]
public sealed class AccountingCategoriesController(AccountingService pageService) : ControllerBase
{
    /// <summary>
    /// 新增本人账户或分类
    /// </summary>
    /// <param name="input">维护提交</param>
    /// <returns>业务结果</returns>
    [HttpPost("categories"), Permission("accounting-categories:create")]
    public async Task<ApiResponse<object>> CreateCategory(AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await pageService.SaveSettingAsync("categories", null, input));
    /// <summary>
    /// 按版本编辑本人账户或分类
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="input">维护提交</param>
    /// <returns>业务结果</returns>
    [HttpPut("categories/{id:long}"), Permission("accounting-categories:update")]
    public async Task<ApiResponse<object>> UpdateCategory(long id, AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await pageService.SaveSettingAsync("categories", id, input));
    /// <summary>
    /// 按版本软删除本人业务记录
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="version">读取时的 UTC 版本</param>
    /// <returns>业务结果</returns>
    [HttpDelete("categories/{id:long}"), Permission("accounting-categories:delete")]
    public async Task<ApiResponse<object>> DeleteCategory(long id, DateTime version) {
        await pageService.DeleteAsync("categories", id, version);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 读取分类树及月度预算
    /// </summary>
    /// <param name="month">业务参数</param>
    /// <param name="from">业务参数</param>
    /// <param name="until">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpGet("budgets"), Permission("accounting-categories:read")]
    public async Task<ApiResponse<object>> Budget(string month, DateTime from, DateTime until, bool recurring = false) => ApiResponse<object>.Create(HttpContext, await pageService.BudgetAsync(month, from, until, recurring));
    /// <summary>
    /// 保存月度预算历史快照
    /// </summary>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPost("budgets"), Permission("accounting-categories:update")]
    public async Task<ApiResponse<object>> SaveBudget(AccountingBudgetInput input) => ApiResponse<object>.Create(HttpContext, await pageService.SaveBudgetAsync(input));
    /// <summary>
    /// 读取预算历史
    /// </summary>
    /// <param name="query">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpGet("budgets/history"), Permission("accounting-categories:read")]
    public async Task<ApiResponse<object>> BudgetHistory([FromQuery] PageQuery query) => ApiResponse<object>.Create(HttpContext, await pageService.BudgetHistoryAsync(query));
    /// <summary>
    /// 读取预算模板
    /// </summary>
    /// <returns>本人业务结果</returns>
    [HttpGet("budget-templates"), Permission("accounting-categories:read")]
    public async Task<ApiResponse<object>> BudgetTemplates() => ApiResponse<object>.Create(HttpContext, await pageService.TemplatesAsync("budget"));
    /// <summary>
    /// 保存当前预算为模板
    /// </summary>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPost("budget-templates"), Permission("accounting-categories:update")]
    public async Task<ApiResponse<object>> SaveBudgetTemplate(AccountingTemplateInput input) { input.Type = "budget"; return ApiResponse<object>.Create(HttpContext, await pageService.SaveTemplateAsync(null, input)); }
    /// <summary>
    /// 软删除本人模板 保留已生成的业务数据
    /// </summary>
    /// <param name="id">模板标识</param>
    /// <param name="version">并发版本</param>
    /// <returns>业务结果</returns>
    [HttpDelete("budget-templates/{id:long}"), Permission("accounting-categories:update")]
    public async Task<ApiResponse<object>> DeleteBudgetTemplate(long id, DateTime version)
    {
        await pageService.DeleteTemplateAsync(id, version, "budget");
        return ApiResponse<object>.Create(HttpContext, null);
    }
}
