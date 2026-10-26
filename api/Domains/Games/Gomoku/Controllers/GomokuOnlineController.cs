using API.Domains.Games.Services;
using API.Domains.Games.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Games.Controllers;
[PersistentAccountCommands,ApiController,Authorize,Route("api/games/gomoku/online")]
public sealed class GomokuOnlineController(GomokuOnlineService service):ControllerBase
{
    [HttpGet,AuthenticatedOnly] public async Task<ApiResponse<object>> List(int page=1,int pageSize=20)=>ApiResponse<object>.Create(HttpContext,await service.List(page,pageSize));
    [HttpGet("{id:long}"),AuthenticatedOnly] public async Task<ApiResponse<object>> Get(long id)=>ApiResponse<object>.Create(HttpContext,await service.Get(id));
    [HttpPost,AuthenticatedOnly] public async Task<ApiResponse<object>> Invite(GomokuInviteInput input)=>ApiResponse<object>.Create(HttpContext,await service.Invite(input));
    [HttpPost("{id:long}/respond"),AuthenticatedOnly] public async Task<ApiResponse<object>> Respond(long id,GomokuRespondInput input)=>ApiResponse<object>.Create(HttpContext,await service.Respond(id,input));
    [HttpPost("{id:long}/cancel"),AuthenticatedOnly] public async Task<ApiResponse<object>> Cancel(long id,GomokuActionInput input)=>ApiResponse<object>.Create(HttpContext,await service.Cancel(id,input));
    [HttpPost("{id:long}/move"),AuthenticatedOnly] public async Task<ApiResponse<object>> Move(long id,GomokuMoveInput input)=>ApiResponse<object>.Create(HttpContext,await service.Move(id,input));
    [HttpPost("{id:long}/resign"),AuthenticatedOnly] public async Task<ApiResponse<object>> Resign(long id,GomokuActionInput input)=>ApiResponse<object>.Create(HttpContext,await service.Resign(id,input));
}
