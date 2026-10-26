using API.Domains.Games.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Games.Controllers;
[PersistentAccountCommands, ApiController, Authorize, Route("api/games/lobby"), ResourcePermission("games-lobby")]
public sealed class GamesLobbyController(GamesService service) : ControllerBase
{
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> Get() => ApiResponse<object>.Create(HttpContext, await service.Lobby());
}
