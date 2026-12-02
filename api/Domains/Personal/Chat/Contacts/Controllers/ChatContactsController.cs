using API.Domains.Personal.Chat.Services;
using API.Domains.Personal.Chat.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Chat.Controllers;
/// <summary>聊天联系人 HTTP 接口</summary>
/// <param name="service">业务服务。</param>
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("account-chat")]
[PersistentAccountCommands, ApiController, Authorize, Route("api/personal/chat/contacts"), ResourcePermission("chat-contacts")]
public sealed class ChatContactsController(ChatService service) : ControllerBase
{
    /// <summary>读取本账号待处理联系人提醒，不受组织切换影响。</summary>
    [HttpGet("notifications"),ResourceAction("read")]
    public async Task<ApiResponse<ContactNotificationsView>> Notifications()=>ApiResponse<ContactNotificationsView>.Create(HttpContext,await service.ContactNotifications());
    /// <summary>聊天联系人：读取列表字段定义。</summary>
    /// <returns>操作结果。</returns>
    [HttpGet("fields"), ResourceAction("read")] public ApiResponse<object> Fields()=>ApiResponse<object>.Create(HttpContext,API.Domains.Personal.Chat.Repositories.ChatRepository.ContactFields);
    /// <summary>聊天联系人：分页查询。</summary>
    /// <param name="page">页码。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="tab">联系人列表分类。</param>
    /// <param name="filters">筛选条件。</param>
    /// <returns>操作结果。</returns>
    [HttpGet("page"), ResourceAction("read")] public async Task<ApiResponse<object>> Page(int page=1,int pageSize=20,string tab="contacts",string? filters=null,string? keyword=null)=>ApiResponse<object>.Create(HttpContext,await service.ContactPage(page,pageSize,tab,filters,keyword));
    /// <summary>聊天联系人：读取列表。</summary>
    /// <param name="page">页码。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <returns>操作结果。</returns>
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List(int page = 1, int pageSize = 20) => ApiResponse<object>.Create(HttpContext, await service.Contacts(page, pageSize));
    /// <summary>聊天联系人：搜索可联系的用户。</summary>
    /// <param name="name">名称。</param>
    /// <returns>操作结果。</returns>
    [HttpGet("find"), ResourceAction("apply")] public async Task<ApiResponse<object>> Find(string name) => ApiResponse<object>.Create(HttpContext, await service.Find(name));
    /// <summary>读取当前账号的联系人详情。</summary>
    [HttpGet("{id:long}"), ResourceAction("read")]
    public async Task<ApiResponse<ChatContactRow>> Detail(long id) => ApiResponse<ChatContactRow>.Create(HttpContext, await service.ContactDetail(id));
    /// <summary>仅修改当前账号为该联系人设置的备注。</summary>
    [HttpPut("{id:long}/remark"), ResourceAction("remark")]
    public async Task<ApiResponse<object>> Remark(long id, ChatRemarkInput input) => ApiResponse<object>.Create(HttpContext, await service.Remark(id, input));
    /// <summary>聊天联系人：提交联系人申请。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("apply"), ResourceAction("apply")] public async Task<ApiResponse<object>> Apply(ChatContactInput input) => ApiResponse<object>.Create(HttpContext, await service.Apply(input));
    /// <summary>聊天联系人：处理联系人申请。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/handle"), ResourceAction("handle")] public async Task<ApiResponse<object>> Handle(long id, ChatHandleInput input) => ApiResponse<object>.Create(HttpContext, await service.Handle(id, input));
    /// <summary>聊天联系人：移除成员或联系人。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("remove"), ResourceAction("remove")] public async Task<ApiResponse<object>> Remove(ChatContactInput input) => ApiResponse<object>.Create(HttpContext, await service.Remove(input));
    /// <summary>聊天联系人：更新联系人屏蔽状态。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("block"), ResourceAction("block")] public async Task<ApiResponse<object>> Block(ChatContactInput input) => ApiResponse<object>.Create(HttpContext, await service.Block(input, true));
    /// <summary>聊天联系人：解除联系人屏蔽。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("unblock"), ResourceAction("block")] public async Task<ApiResponse<object>> Unblock(ChatContactInput input) => ApiResponse<object>.Create(HttpContext, await service.Block(input, false));
}
