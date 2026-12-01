using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Controllers;

[ServiceFilter(typeof(PersonalReadService))]
[ApiController, Authorize, Route("api/personal/notes/notebooks"), ResourcePermission("notes")]
public sealed class NotesSharingController(NoteSharingService service) : ControllerBase
{
    [HttpGet("users"), Permission("notebooks:share")]
    public async Task<ApiResponse<object>> Users([FromQuery] string keyword = "") =>
        ApiResponse<object>.Create(HttpContext, await service.UsersAsync(keyword));

    [HttpGet("invitations"), Permission("notebooks:read")]
    public async Task<ApiResponse<object>> Invitations() =>
        ApiResponse<object>.Create(HttpContext, await service.InvitationsAsync());

    [HttpPost("invitations/{id:long}/reply"), Permission("notebooks:share")]
    public async Task<ApiResponse<object>> Reply(long id, NoteReplyInput input) =>
        ApiResponse<object>.Create(HttpContext, await service.ReplyAsync(id, input.Accept!.Value));

    [HttpGet("{id:long}/members"), Permission("notebooks:share")]
    public async Task<ApiResponse<object>> Members(long id) =>
        ApiResponse<object>.Create(HttpContext, await service.MembersAsync(id));

    [HttpPost("{id:long}/invitations"), Permission("notebooks:share")]
    public async Task<ApiResponse<object>> Invite(long id, NoteInviteInput input) =>
        ApiResponse<object>.Create(HttpContext, await service.InviteAsync(id, input.UserName));

    [HttpDelete("{id:long}/members/{user:long}"), Permission("notebooks:share")]
    public async Task<ApiResponse<object>> Remove(long id, long user) =>
        ApiResponse<object>.Create(HttpContext, await service.RemoveAsync(id, user));
}
