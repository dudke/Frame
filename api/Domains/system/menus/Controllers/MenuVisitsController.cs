// 页面路由 /system/menus
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.SystemManagement.Controllers;

/// <summary>
/// 本人菜单访问记录 每个菜单继续校验原有导航授权
/// </summary>
/// <param name="service">菜单访问业务</param>
[ApiController, Authorize, AuthenticatedOnly, Route("api/menu-visits")]
public sealed class MenuVisitsController(MenuVisitService service) : ControllerBase
{
    /// <summary>
    /// 记录成功进入的菜单 不接受客户端账号组织和计数
    /// </summary>
    /// <param name="input">菜单编码</param>
    /// <returns>记录结果</returns>
    [HttpPost]
    public async Task<ApiResponse<object>> Record(MenuVisitInput input)
    {
        await service.RecordAsync(input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 读取本人最近访问且仍有权限的菜单
    /// </summary>
    /// <returns>最近访问列表</returns>
    [HttpGet]
    public async Task<ApiResponse<MenuVisitDto[]>> Recent() => ApiResponse<MenuVisitDto[]>.Create(HttpContext, await service.RecentAsync());
}
