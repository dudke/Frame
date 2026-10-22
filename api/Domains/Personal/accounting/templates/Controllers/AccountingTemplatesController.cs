// 页面路由 /personal/accounting/templates
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Controllers;
/// <summary>
/// 模板页面接口 保留独立授权并复用所属功能业务服务
/// </summary>
/// <param name="pageService">所属功能共用业务服务</param>
[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/personal/accounting"), ResourcePermission("accounting")]
public sealed class AccountingTemplatesController(AccountingService pageService) : ControllerBase
{
    /// <summary>
    /// 读取快捷模板配置
    /// </summary>
    /// <returns>本人业务结果</returns>
    [HttpGet("templates"), Permission("accounting-templates:read")]
    public async Task<ApiResponse<object>> Templates() => ApiResponse<object>.Create(HttpContext, await pageService.TemplatesAsync("entry"));
    /// <summary>
    /// 新增快捷模板
    /// </summary>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPost("templates"), Permission("accounting-templates:create")]
    public async Task<ApiResponse<object>> CreateTemplate(AccountingTemplateInput input) { input.Type = "entry"; return ApiResponse<object>.Create(HttpContext, await pageService.SaveTemplateAsync(null, input)); }
    /// <summary>
    /// 编辑快捷模板
    /// </summary>
    /// <param name="id">业务参数</param>
    /// <param name="input">业务参数</param>
    /// <returns>本人业务结果</returns>
    [HttpPut("templates/{id:long}"), Permission("accounting-templates:update")]
    public async Task<ApiResponse<object>> UpdateTemplate(long id, AccountingTemplateInput input) { input.Type = "entry"; return ApiResponse<object>.Create(HttpContext, await pageService.SaveTemplateAsync(id, input)); }
    /// <summary>
    /// 软删除本人模板 保留已生成的业务数据
    /// </summary>
    /// <param name="id">模板标识</param>
    /// <param name="version">并发版本</param>
    /// <returns>业务结果</returns>
    [HttpDelete("templates/{id:long}"), Permission("accounting-templates:delete")]
    public async Task<ApiResponse<object>> DeleteTemplate(long id, DateTime version)
    {
        await pageService.DeleteTemplateAsync(id, version, "entry");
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
    public async Task<ApiResponse<object>> TemplatePage([FromQuery] PageQuery query) => ApiResponse<object>.Create(HttpContext, await pageService.TemplatePageAsync(query));
    /// <summary>
    /// 读取本人快捷模板
    /// </summary>
    /// <param name="id">模板标识</param>
    /// <returns>配置详情</returns>
    [HttpGet("templates/{id:long}"), Permission("accounting-templates:read")]
    public async Task<ApiResponse<object>> TemplateDetail(long id) => ApiResponse<object>.Create(HttpContext, await pageService.TemplateDetailAsync(id));
    /// <summary>
    /// 模板配置只获取录入所需本人名称
    /// </summary>
    /// <returns>本人分类与账户</returns>
    [HttpGet("templates/context"), Permission("accounting-templates:read")]
    public async Task<ApiResponse<object>> TemplateContext() => ApiResponse<object>.Create(HttpContext, await pageService.ContextAsync());
}
