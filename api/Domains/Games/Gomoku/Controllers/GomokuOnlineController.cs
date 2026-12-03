using API.Domains.Games.Services;
using API.Domains.Games.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Games.Controllers;
/// <summary>在线五子棋 HTTP 接口</summary>
/// <param name="service">业务服务。</param>
[PersistentAccountCommands,ApiController,Authorize,Route("api/games/gomoku/online")]
public sealed class GomokuOnlineController(GomokuOnlineService service):ControllerBase
{
    [HttpPost("{id:long}/settings"),AuthenticatedOnly] public async Task<ApiResponse<object>> Settings(long id,GomokuSetupInput input)=>ApiResponse<object>.Create(HttpContext,await service.Setup(id,"settings",input));
    [HttpPost("{id:long}/start"),AuthenticatedOnly] public async Task<ApiResponse<object>> Start(long id,GomokuSetupInput input)=>ApiResponse<object>.Create(HttpContext,await service.Setup(id,"start",input));
    [HttpPost("{id:long}/choose"),AuthenticatedOnly] public async Task<ApiResponse<object>> Choose(long id,GomokuSetupInput input)=>ApiResponse<object>.Create(HttpContext,await service.Setup(id,"choose",input));
    [HttpPost("{id:long}/confirm"),AuthenticatedOnly] public async Task<ApiResponse<object>> Confirm(long id,GomokuSetupInput input)=>ApiResponse<object>.Create(HttpContext,await service.Setup(id,"confirm",input));
    /// <summary>在线五子棋：读取列表。</summary>
    /// <param name="page">页码。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <returns>操作结果。</returns>
    [HttpGet,AuthenticatedOnly] public async Task<ApiResponse<object>> List(int page=1,int pageSize=20)=>ApiResponse<object>.Create(HttpContext,await service.List(page,pageSize));
    [HttpGet("invitations"),AuthenticatedOnly] public async Task<ApiResponse<object>> Invitations()=>ApiResponse<object>.Create(HttpContext,await service.Invitations());
    [HttpGet("notifications"),AuthenticatedOnly] public async Task<ApiResponse<object>> Notifications()=>ApiResponse<object>.Create(HttpContext,await service.Notifications());
    /// <summary>在线五子棋：读取详情。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    [HttpGet("{id:long}"),AuthenticatedOnly] public async Task<ApiResponse<object>> Get(long id)=>ApiResponse<object>.Create(HttpContext,await service.Get(id));
    /// <summary>在线五子棋：发出邀请。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost,AuthenticatedOnly] public async Task<ApiResponse<object>> Invite(GomokuInviteInput input)=>ApiResponse<object>.Create(HttpContext,await service.Invite(input));
    /// <summary>在线五子棋：接受或拒绝对局邀请。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/respond"),AuthenticatedOnly] public async Task<ApiResponse<object>> Respond(long id,GomokuRespondInput input)=>ApiResponse<object>.Create(HttpContext,await service.Respond(id,input));
    /// <summary>在线五子棋：取消未开始的对局邀请。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/cancel"),AuthenticatedOnly] public async Task<ApiResponse<object>> Cancel(long id,GomokuActionInput input)=>ApiResponse<object>.Create(HttpContext,await service.Cancel(id,input));
    /// <summary>在线五子棋：校验回合并提交落子。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/move"),AuthenticatedOnly] public async Task<ApiResponse<object>> Move(long id,GomokuMoveInput input)=>ApiResponse<object>.Create(HttpContext,await service.Move(id,input));
    /// <summary>在线五子棋：认输并结束对局。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/resign"),AuthenticatedOnly] public async Task<ApiResponse<object>> Resign(long id,GomokuActionInput input)=>ApiResponse<object>.Create(HttpContext,await service.Resign(id,input));
    [HttpPost("{id:long}/pause"),AuthenticatedOnly] public async Task<ApiResponse<object>> RequestPause(long id,GomokuActionInput input)=>ApiResponse<object>.Create(HttpContext,await service.RequestPause(id,input));
    [HttpPost("{id:long}/pause-response"),AuthenticatedOnly] public async Task<ApiResponse<object>> RespondPause(long id,GomokuRespondInput input)=>ApiResponse<object>.Create(HttpContext,await service.RespondPause(id,input));
    [HttpPost("{id:long}/resume"),AuthenticatedOnly] public async Task<ApiResponse<object>> Resume(long id,GomokuActionInput input)=>ApiResponse<object>.Create(HttpContext,await service.Resume(id,input));
}
