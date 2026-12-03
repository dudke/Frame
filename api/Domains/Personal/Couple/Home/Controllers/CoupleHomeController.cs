// 页面路由 /personal/couple/home
using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Couple.Controllers;

/// <summary>
/// 共享空间关系概览接口 保留原有关系与动作授权
/// </summary>
/// <param name="service">共享空间业务服务</param>
[ApiController, Authorize, Route("api/personal/couple"), ResourcePermission("couple")]
public sealed class CoupleHomeController(CoupleService service) : ControllerBase
{
    [HttpGet("invitations"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Invitations() => ApiResponse<object>.Create(HttpContext, await service.Invitations());
    /// <summary>
    /// 读取关系与邀请
    /// </summary>
    /// <param name="partnerDetails">是否读取当前伙伴主动共享的个人档案。</param>
    /// <returns>首页</returns>
    [HttpGet, ResourceAction("read")]
    public async Task<ApiResponse<object>> Home([FromQuery] bool partnerDetails = false) => ApiResponse<object>.Create(HttpContext, await service.Home(partnerDetails));
    /// <summary>
    /// 邀请专用用户选项
    /// </summary>
    /// <param name="keyword">搜索</param>
    /// <returns>用户</returns>
    [HttpGet("users"), ResourceAction("invite")]
    public async Task<ApiResponse<object>> Users([FromQuery] string keyword = "") => ApiResponse<object>.Create(HttpContext, await service.Users(keyword));
    /// <summary>
    /// 创建定向邀请
    /// </summary>
    /// <param name="input">邀请</param>
    /// <returns>邀请凭据</returns>
    [HttpPost("invitations"), ResourceAction("invite")]
    public async Task<ApiResponse<object>> Invite(CoupleInviteInput input) => ApiResponse<object>.Create(HttpContext, await service.Invite(input));
    /// <summary>
    /// 受邀人明确接受
    /// </summary>
    /// <param name="id">邀请</param>
    /// <param name="input">来源与幂等标识</param>
    /// <returns>关系</returns>
    [HttpPost("invitations/{id:long}/accept"), ResourceAction("invite")]
    public async Task<ApiResponse<object>> Accept(long id, CoupleActionInput input) => ApiResponse<object>.Create(HttpContext, await service.Relationship(id, "accept", input));
    /// <summary>
    /// 拒绝或撤销邀请
    /// </summary>
    /// <param name="id">邀请</param>
    /// <returns>状态</returns>
    [HttpPost("invitations/{id:long}/revoke"), ResourceAction("invite")]
    public async Task<ApiResponse<object>> Revoke(long id) => ApiResponse<object>.Create(HttpContext, await service.Relationship(id, "revoke"));
    /// <summary>
    /// 任意一方解除绑定
    /// </summary>
    /// <param name="id">关系</param>
    /// <returns>状态</returns>
    [HttpPost("relationships/{id:long}/unbind"), ResourceAction("unbind")]
    public async Task<ApiResponse<object>> Unbind(long id, CoupleUnbindInput input) => ApiResponse<object>.Create(HttpContext, await service.Unbind(id, input));
    /// <summary>
    /// 更正在一起日期
    /// </summary>
    /// <param name="id">关系</param>
    /// <param name="input">日期</param>
    /// <returns>关系</returns>
    [HttpPut("relationships/{id:long}/date"), ResourceAction("update")]
    public async Task<ApiResponse<object>> Together(long id, CoupleInviteInput input) => ApiResponse<object>.Create(HttpContext, await service.Together(id, input));
    /// <summary>
    /// 本人经期估计
    /// </summary>
    /// <returns>统计</returns>
    [HttpGet("period-statistics"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Statistics() => ApiResponse<object>.Create(HttpContext, await service.Statistics());
}
