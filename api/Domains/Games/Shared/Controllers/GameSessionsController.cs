using API.Domains.Games.Services;
using API.Domains.Games.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Games.Controllers;
[PersistentAccountCommands, ApiController, Authorize, Route("api/games/sessions")]
public sealed class GameSessionsController(GamesService service) : ControllerBase
{
    // 服务层读取对局后按实际游戏分别验证 play 按钮，不接受客户端 owner 或权限前缀。
    [HttpGet("{game}"), AuthenticatedOnly] public async Task<ApiResponse<object>> Active(string game) => ApiResponse<object>.Create(HttpContext, await service.Active(game));
    [HttpPost, AuthenticatedOnly] public async Task<ApiResponse<object>> Start(GameStartInput input) => ApiResponse<object>.Create(HttpContext, await service.Start(input));
    [HttpPut("{id:long}"), AuthenticatedOnly] public async Task<ApiResponse<object>> Save(long id, GameSaveInput input) => ApiResponse<object>.Create(HttpContext, await service.Save(id, input, false));
    [HttpPost("{id:long}/finish"), AuthenticatedOnly] public async Task<ApiResponse<object>> Finish(long id, GameSaveInput input) => ApiResponse<object>.Create(HttpContext, await service.Save(id, input, true));
}
