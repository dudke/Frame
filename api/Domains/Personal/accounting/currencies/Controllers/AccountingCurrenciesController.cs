// 页面路由 /personal/accounting/currencies
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Controllers;
/// <summary>
/// 汇率页面接口 保留独立授权并复用所属功能业务服务
/// </summary>
/// <param name="pageService">所属功能共用业务服务</param>
[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/personal/accounting"), ResourcePermission("accounting")]
public sealed class AccountingCurrenciesController(AccountingService pageService) : ControllerBase
{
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
    public async Task<ApiResponse<object>> Currencies([FromQuery] PageQuery query) => ApiResponse<object>.Create(HttpContext, await pageService.CurrencyPageAsync(query));
    /// <summary>
    /// 读取本人汇率配置
    /// </summary>
    /// <param name="id">本人汇率</param>
    /// <returns>配置详情</returns>
    [HttpGet("currencies/{id:long}"), Permission("accounting-currencies:read")]
    public async Task<ApiResponse<object>> Currency(long id) => ApiResponse<object>.Create(HttpContext, await pageService.CurrencyDetailAsync(id));
    /// <summary>
    /// 新增本人币种与汇率
    /// </summary>
    /// <param name="input">币种配置</param>
    /// <returns>新增结果</returns>
    [HttpPost("currencies"), Permission("accounting-currencies:create")]
    public async Task<ApiResponse<object>> CreateCurrency(AccountingCurrencyCreateInput input) => ApiResponse<object>.Create(HttpContext, await pageService.CreateCurrencyAsync(input));
    /// <summary>
    /// 按版本编辑本人汇率
    /// </summary>
    /// <param name="id">本人汇率</param>
    /// <param name="input">配置修改</param>
    /// <returns>保存结果</returns>
    [HttpPut("currencies/{id:long}"), Permission("accounting-currencies:update")]
    public async Task<ApiResponse<object>> UpdateCurrency(long id, AccountingCurrencyInput input) => ApiResponse<object>.Create(HttpContext, await pageService.SaveCurrencyAsync(id, input));
}
