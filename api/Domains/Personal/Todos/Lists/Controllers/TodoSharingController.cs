using API.Domains.Personal.Todos.Dtos;
using API.Domains.Personal.Todos.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Todos.Controllers;

[ApiController, Authorize, Route("api/personal/todos/lists"), ResourcePermission("todos-lists")]
public sealed class TodoSharingController(TodoSharingService service) : ControllerBase
{
    [HttpGet("users"), ResourceAction("share")]
    public async Task<ApiResponse<object>> Users([FromQuery] string keyword = "") =>
        ApiResponse<object>.Create(HttpContext, await service.UsersAsync(keyword));

    [HttpGet("invitations"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Invitations() =>
        ApiResponse<object>.Create(HttpContext, await service.InvitationsAsync());

    [HttpPost("invitations/{id:long}/reply"), ResourceAction("share")]
    public async Task<ApiResponse<object>> Reply(long id, TodoReplyInput input) =>
        ApiResponse<object>.Create(HttpContext, await service.ReplyAsync(id, input.Accept!.Value));

    [HttpGet("{id:long}/members"), ResourceAction("share")]
    public async Task<ApiResponse<object>> Members(long id) =>
        ApiResponse<object>.Create(HttpContext, await service.MembersAsync(id));

    [HttpPost("{id:long}/invitations"), ResourceAction("share")]
    public async Task<ApiResponse<object>> Invite(long id, TodoInviteInput input) =>
        ApiResponse<object>.Create(HttpContext, await service.InviteAsync(id, input.UserName));

    [HttpDelete("{id:long}/members/{user:long}"), ResourceAction("share")]
    public async Task<ApiResponse<object>> Remove(long id, long user) =>
        ApiResponse<object>.Create(HttpContext, await service.RemoveAsync(id, user));
}
