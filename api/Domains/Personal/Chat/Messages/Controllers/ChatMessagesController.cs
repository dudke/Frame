using API.Domains.Personal.Chat.Services;
using API.Domains.Personal.Chat.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Chat.Controllers;
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("account-chat")]
[PersistentAccountCommands, ApiController, Authorize, Route("api/personal/chat/messages"), ResourcePermission("chat-messages")]
public sealed class ChatMessagesController(ChatService service, ChatFileService files) : ControllerBase
{
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List(int page = 1, int pageSize = 20, string? keyword = null) => ApiResponse<object>.Create(HttpContext, await service.Conversations(page, pageSize, keyword));
    [HttpGet("unread"), ResourceAction("read")] public async Task<ApiResponse<object>> Unread() => ApiResponse<object>.Create(HttpContext, await service.Unread());
    [HttpPost("open"), ResourceAction("send")] public async Task<ApiResponse<object>> Open(ChatContactInput input) => ApiResponse<object>.Create(HttpContext, await service.Open(input));
    [HttpGet("{id:long}"), ResourceAction("read")] public async Task<ApiResponse<object>> History(long id, long before = 0, long after = 0, int pageSize = 50, string? filters = null) => ApiResponse<object>.Create(HttpContext, await service.Messages(id, before, after, pageSize, filters));
    [HttpPost("{id:long}/attachments"), ResourceAction("send")] public async Task<ApiResponse<object>> Upload(long id,IFormFile file,[FromForm]string clientRequestId,CancellationToken token)=>ApiResponse<object>.Create(HttpContext,await files.Upload(id,file,clientRequestId,token));
    [HttpGet("{id:long}/attachments/{fileId:long}"), ResourceAction("read")] public async Task<IActionResult> Download(long id,long fileId){var result=await files.Download(id,fileId);Response.Headers["X-Content-Type-Options"]="nosniff";return File(result.Stream,result.File.ContentType,result.File.FileName,enableRangeProcessing:true);}
    [HttpPost("{id:long}/send"), ResourceAction("send")] public async Task<ApiResponse<object>> Send(long id, ChatSendInput input) => ApiResponse<object>.Create(HttpContext, await service.Send(id, input));
    [HttpPost("{id:long}/read"), ResourceAction("read-state")] public async Task<ApiResponse<object>> Read(long id, ChatReadInput input) => ApiResponse<object>.Create(HttpContext, await service.Read(id, input));
    [HttpPut("{id:long}/preferences"), ResourceAction("preferences")] public async Task<ApiResponse<object>> Preferences(long id, ChatPreferenceInput input) => ApiResponse<object>.Create(HttpContext, await service.Preferences(id, input));
}
