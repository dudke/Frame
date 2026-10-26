using API.Domains.Personal.Chat.Services;
using API.Domains.Personal.Chat.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Chat.Controllers;
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("account-chat")]
[PersistentAccountCommands, ApiController, Authorize, Route("api/personal/chat/contacts"), ResourcePermission("chat-contacts")]
public sealed class ChatContactsController(ChatService service) : ControllerBase
{
    [HttpGet("fields"), ResourceAction("read")] public ApiResponse<object> Fields()=>ApiResponse<object>.Create(HttpContext,API.Domains.Personal.Chat.Repositories.ChatRepository.ContactFields);
    [HttpGet("page"), ResourceAction("read")] public async Task<ApiResponse<object>> Page(int page=1,int pageSize=20,string tab="contacts",string? filters=null)=>ApiResponse<object>.Create(HttpContext,await service.ContactPage(page,pageSize,tab,filters));
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List(int page = 1, int pageSize = 20) => ApiResponse<object>.Create(HttpContext, await service.Contacts(page, pageSize));
    [HttpGet("find"), ResourceAction("apply")] public async Task<ApiResponse<object>> Find(string name) => ApiResponse<object>.Create(HttpContext, await service.Find(name));
    [HttpPost("apply"), ResourceAction("apply")] public async Task<ApiResponse<object>> Apply(ChatContactInput input) => ApiResponse<object>.Create(HttpContext, await service.Apply(input));
    [HttpPost("{id:long}/handle"), ResourceAction("handle")] public async Task<ApiResponse<object>> Handle(long id, ChatHandleInput input) => ApiResponse<object>.Create(HttpContext, await service.Handle(id, input));
    [HttpPost("remove"), ResourceAction("remove")] public async Task<ApiResponse<object>> Remove(ChatContactInput input) => ApiResponse<object>.Create(HttpContext, await service.Remove(input));
    [HttpPost("block"), ResourceAction("block")] public async Task<ApiResponse<object>> Block(ChatContactInput input) => ApiResponse<object>.Create(HttpContext, await service.Block(input, true));
    [HttpPost("unblock"), ResourceAction("block")] public async Task<ApiResponse<object>> Unblock(ChatContactInput input) => ApiResponse<object>.Create(HttpContext, await service.Block(input, false));
}
