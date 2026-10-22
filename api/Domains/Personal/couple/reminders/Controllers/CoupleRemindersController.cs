// 页面路由 /personal/couple/reminders
using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Couple.Controllers;

/// <summary>
/// 共享空间reminders页面接口 保留原有关系及动作授权
/// </summary>
/// <param name="service">共享空间业务服务</param>
[ApiController, Authorize, Route("api/personal/couple"), ResourcePermission("couple")]
public sealed class CoupleRemindersController(CoupleService service) : ControllerBase
{
    /// <summary>
    /// 本人提醒中心
    /// </summary>
    /// <returns>提醒</returns>
    [HttpGet("reminders"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Reminders() => ApiResponse<object>.Create(HttpContext, await service.Reminders());
    /// <summary>
    /// 标记已读
    /// </summary>
    /// <param name="id">提醒</param>
    /// <returns>结果</returns>
    [HttpPost("reminders/{id:long}/read"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Read(long id) => ApiResponse<object>.Create(HttpContext, await service.ReadReminder(id));
}
