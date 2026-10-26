// 页面路由 /personal/couple/calendar
using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Couple.Controllers;

/// <summary>
/// 共享空间calendar页面接口 保留原有关系及动作授权
/// </summary>
/// <param name="service">共享空间业务服务</param>
[ApiController, Authorize, Route("api/personal/couple"), ResourcePermission("couple")]
public sealed class CoupleCalendarController(CoupleService service) : ControllerBase
{
    /// <summary>
    /// 日历聚合 不复制生日和纪念日
    /// </summary>
    /// <param name="from">开始日期</param>
    /// <param name="until">结束日期</param>
    /// <returns>日历事件</returns>
    [HttpGet("calendar"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Calendar([FromQuery] string from, [FromQuery] string until) => ApiResponse<object>.Create(HttpContext, await service.Calendar(from, until));
}
