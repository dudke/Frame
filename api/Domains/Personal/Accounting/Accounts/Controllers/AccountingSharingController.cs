using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Controllers;
/// <summary>共享账本 HTTP 接口</summary>
/// <param name="service">业务服务。</param>
[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/personal/accounting/accounts"), ResourcePermission("accounting")]
public sealed class AccountingSharingController(AccountingSharingService service) : ControllerBase
{
    [HttpGet("users"), Permission("accounting-accounts:share")]
    public async Task<ApiResponse<object>> Users([FromQuery] string keyword = "") => ApiResponse<object>.Create(HttpContext, await service.UsersAsync(keyword));
    /// <summary>共享账本：读取收到的共享邀请。</summary>
    /// <returns>操作结果。</returns>
    [HttpGet("invitations"), Permission("accounting-accounts:read")]
    public async Task<ApiResponse<object>> Invitations() => ApiResponse<object>.Create(HttpContext, await service.InvitationsAsync());
    /// <summary>共享账本：答复共享邀请。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("invitations/{id:long}/reply"), Permission("accounting-accounts:share")]
    public async Task<ApiResponse<object>> Reply(long id, AccountingInviteReply input) => ApiResponse<object>.Create(HttpContext, await service.ReplyAsync(id, input.Accept));
    /// <summary>共享账本：读取成员列表。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    [HttpGet("{id:long}/members"), Permission("accounting-accounts:read")]
    public async Task<ApiResponse<object>> Members(long id) => ApiResponse<object>.Create(HttpContext, await service.MembersAsync(id));
    /// <summary>共享账本：发出邀请。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/invitations"), Permission("accounting-accounts:share")]
    public async Task<ApiResponse<object>> Invite(long id, AccountingInviteInput input) => ApiResponse<object>.Create(HttpContext, await service.InviteAsync(id, input.UserName));
    /// <summary>共享账本：移除成员或联系人。</summary>
    /// <param name="id">标识。</param>
    /// <param name="user">用户标识。</param>
    /// <returns>操作结果。</returns>
    [HttpDelete("{id:long}/members/{user:long}"), Permission("accounting-accounts:share")]
    public async Task<ApiResponse<object>> Remove(long id, long user) => ApiResponse<object>.Create(HttpContext, await service.RemoveAsync(id, user));
}
