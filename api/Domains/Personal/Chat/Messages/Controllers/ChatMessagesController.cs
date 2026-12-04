using API.Domains.Personal.Chat.Services;
using API.Domains.Personal.Chat.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Chat.Controllers;
/// <summary>聊天消息 HTTP 接口</summary>
/// <param name="service">业务服务。</param>
/// <param name="files">附件服务。</param>
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("account-chat")]
[PersistentAccountCommands, ApiController, Authorize, Route("api/personal/chat/messages"), ResourcePermission("chat-messages")]
public sealed class ChatMessagesController(ChatService service, ChatFileService files) : ControllerBase
{
    /// <summary>聊天消息：读取列表。</summary>
    /// <param name="page">页码。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="keyword">搜索关键字。</param>
    /// <returns>操作结果。</returns>
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List(int page = 1, int pageSize = 20, string? keyword = null) => ApiResponse<object>.Create(HttpContext, await service.Conversations(page, pageSize, keyword));
    /// <summary>聊天消息：读取未读消息总数。</summary>
    /// <returns>操作结果。</returns>
    [HttpGet("unread"), ResourceAction("read")] public async Task<ApiResponse<object>> Unread() => ApiResponse<object>.Create(HttpContext, await service.Unread());
    /// <summary>聊天消息：打开与联系人的会话。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("open"), ResourceAction("send")] public async Task<ApiResponse<object>> Open(ChatContactInput input) => ApiResponse<object>.Create(HttpContext, await service.Open(input));
    /// <summary>聊天消息：分页读取历史记录。</summary>
    /// <param name="id">标识。</param>
    /// <param name="before">向前分页的消息序号。</param>
    /// <param name="after">向后分页的消息序号。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="filters">筛选条件。</param>
    /// <returns>操作结果。</returns>
    [HttpGet("{id:long}"), ResourceAction("read")] public async Task<ApiResponse<object>> History(long id, long before = 0, long after = 0, int pageSize = 50, string? filters = null, string? kind = null) => ApiResponse<object>.Create(HttpContext, await service.Messages(id, before, after, pageSize, filters, kind));
    /// <summary>读取本人联系人对应的会话标识，尚无会话返回空。</summary>
    [HttpGet("contact/{contactId:long}"), ResourceAction("read")] public async Task<ApiResponse<object>> ContactConversation(long contactId) => ApiResponse<object>.Create(HttpContext, new { id = await service.ContactConversation(contactId) });
    /// <summary>聊天消息：保存已校验的上传附件。</summary>
    /// <param name="id">标识。</param>
    /// <param name="file">上传文件。</param>
    /// <param name="clientRequestId">客户端幂等请求标识。</param>
    /// <param name="token">取消令牌。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/attachments"), ResourceAction("send")] public async Task<ApiResponse<object>> Upload(long id,IFormFile file,[FromForm]string clientRequestId,CancellationToken token)=>ApiResponse<object>.Create(HttpContext,ChatAttachmentView.From(await files.Upload(id,file,clientRequestId,token)));
    /// <summary>聊天消息：读取有权访问的附件。</summary>
    /// <param name="id">标识。</param>
    /// <param name="fileId">附件标识。</param>
    /// <returns>操作结果。</returns>
    [HttpGet("{id:long}/attachments/{fileId:long}"), ResourceAction("read")] public async Task<IActionResult> Download(long id,long fileId){var result=await files.Download(id,fileId);Response.Headers["X-Content-Type-Options"]="nosniff";return File(result.Stream,result.File.ContentType,result.File.FileName,enableRangeProcessing:true);}
    /// <summary>聊天消息：发送消息并通知会话参与者。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/send"), ResourceAction("send")] public async Task<ApiResponse<object>> Send(long id, ChatSendInput input) => ApiResponse<object>.Create(HttpContext, await service.Send(id, input));
    /// <summary>聊天消息：标记消息或提醒为已读。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/read"), ResourceAction("read-state")] public async Task<ApiResponse<object>> Read(long id, ChatReadInput input) => ApiResponse<object>.Create(HttpContext, await service.Read(id, input));
    /// <summary>聊天消息：保存会话置顶与隐藏偏好。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPut("{id:long}/preferences"), ResourceAction("preferences")] public async Task<ApiResponse<object>> Preferences(long id, ChatPreferenceInput input) => ApiResponse<object>.Create(HttpContext, await service.Preferences(id, input));
}
