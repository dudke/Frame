using API.Domains.Configuration.Services;
// 页面路由 /personal/couple/question
using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Couple.Controllers;

/// <summary>
/// 共享空间question页面接口 保留原有关系及动作授权
/// </summary>
/// <param name="dictionaries">当前组织字典服务</param>
[ApiController, Authorize, Route("api/personal/couple"), ResourcePermission("couple")]
public sealed class CoupleQuestionController(SystemInfrastructureService dictionaries) : ControllerBase
{
    /// <summary>
    /// 预设问题 不写入任何自动打卡记录
    /// </summary>
    /// <returns>问题</returns>
    [HttpGet("questions"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Questions() => ApiResponse<object>.Create(HttpContext, (await dictionaries.DictionaryOptionsAsync("couple_question_preset")).Select(x => x.Name));
}
