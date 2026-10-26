using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Controllers;
[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/personal/accounting/accounts"), ResourcePermission("accounting")]
public sealed class AccountingSharingController(AccountingSharingService service) : ControllerBase
{
    [HttpGet("invitations"), Permission("accounting-accounts:read")]
    public async Task<ApiResponse<object>> Invitations() => ApiResponse<object>.Create(HttpContext, await service.InvitationsAsync());
    [HttpPost("invitations/{id:long}/reply"), Permission("accounting-accounts:share")]
    public async Task<ApiResponse<object>> Reply(long id, AccountingInviteReply input) => ApiResponse<object>.Create(HttpContext, await service.ReplyAsync(id, input.Accept));
    [HttpGet("{id:long}/members"), Permission("accounting-accounts:read")]
    public async Task<ApiResponse<object>> Members(long id) => ApiResponse<object>.Create(HttpContext, await service.MembersAsync(id));
    [HttpPost("{id:long}/invitations"), Permission("accounting-accounts:share")]
    public async Task<ApiResponse<object>> Invite(long id, AccountingInviteInput input) => ApiResponse<object>.Create(HttpContext, await service.InviteAsync(id, input.UserName));
    [HttpDelete("{id:long}/members/{user:long}"), Permission("accounting-accounts:share")]
    public async Task<ApiResponse<object>> Remove(long id, long user) => ApiResponse<object>.Create(HttpContext, await service.RemoveAsync(id, user));
}
