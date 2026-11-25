// 页面路由 /personal/accounting/accounts
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Controllers;
/// <summary>
/// 账户页面接口 保留独立授权并复用所属功能业务服务
/// </summary>
/// <param name="pageService">所属功能共用业务服务</param>
[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/personal/accounting"), ResourcePermission("accounting")]
public sealed class AccountingAccountsController(AccountingService pageService) : ControllerBase
{
    /// <summary>设置本人默认账本，不授予账本写入权限。</summary>
    [HttpPut("accounts/{id:long}/default"), Permission("accounting-accounts:update")]
    public async Task<ApiResponse<object>> DefaultAccount(long id) => ApiResponse<object>.Create(HttpContext, await pageService.SetDefaultAccountAsync(id));
    /// <summary>
    /// 读取独立页面工作区
    /// </summary>
    /// <returns>业务结果</returns>
    /// <param name="query">标准查询分页</param>
    [HttpGet("accounts"), Permission("accounting-accounts:read")]
    public async Task<ApiResponse<object>> Accounts([FromQuery] PageQuery query) => ApiResponse<object>.Create(HttpContext, await pageService.AccountPageAsync(query));
    /// <summary>
    /// 新增本人账户或分类
    /// </summary>
    /// <param name="input">维护提交</param>
    /// <returns>业务结果</returns>
    [HttpPost("accounts"), Permission("accounting-accounts:create")]
    public async Task<ApiResponse<object>> CreateAccount(AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await pageService.SaveSettingAsync("accounts", null, input));
    /// <summary>
    /// 按版本编辑本人账户或分类
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="input">维护提交</param>
    /// <returns>业务结果</returns>
    [HttpPut("accounts/{id:long}"), Permission("accounting-accounts:update")]
    public async Task<ApiResponse<object>> UpdateAccount(long id, AccountingSettingInput input) => ApiResponse<object>.Create(HttpContext, await pageService.SaveSettingAsync("accounts", id, input));
    /// <summary>
    /// 按版本软删除本人业务记录
    /// </summary>
    /// <param name="id">本人流水标识</param>
    /// <param name="version">读取时的 UTC 版本</param>
    /// <returns>业务结果</returns>
    [HttpDelete("accounts/{id:long}"), Permission("accounting-accounts:delete")]
    public async Task<ApiResponse<object>> DeleteAccount(long id, DateTime version) {
        await pageService.DeleteAsync("accounts", id, version);
        return ApiResponse<object>.Create(HttpContext, null);
    }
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
    public async Task<ApiResponse<object>> AccountDetail(long id) => ApiResponse<object>.Create(HttpContext, await pageService.AccountDetailAsync(id));
}
