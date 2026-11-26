// 页面路由 /personal/accounting/overview
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Controllers;
/// <summary>
/// 收支概览页面接口 保留独立授权并复用所属功能业务服务
/// </summary>
/// <param name="pageService">所属功能共用业务服务</param>
[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/personal/accounting"), ResourcePermission("accounting")]
public sealed class AccountingOverviewController(AccountingService pageService) : ControllerBase
{
    /// <summary>
    /// 读取独立页面工作区
    /// </summary>
    /// <param name="from">UTC 起点</param>
    /// <param name="until">UTC 终点</param>
    /// <returns>业务结果</returns>
    /// <param name="month">本地业务月份</param>
    /// <param name="accountId">记账账户标识。</param>
    /// <param name="contributorId">记录创建者用户标识。</param>
    [HttpGet("overview"), Permission("accounting-overview:read")]
    public async Task<ApiResponse<object>> Overview(string month, DateTime from, DateTime until, long? accountId = null, long? contributorId = null, bool recurring = false, bool useDefaultAccount = false, bool summary = false, bool includeBudget = true, bool includeRecent = true) => ApiResponse<object>.Create(HttpContext, await pageService.WorkspaceAsync(from, until, month, accountId, contributorId, recurring, useDefaultAccount, summary, includeBudget, includeRecent));
}
