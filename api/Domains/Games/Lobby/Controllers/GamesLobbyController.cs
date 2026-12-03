using API.Domains.Games.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Games.Controllers;
/// <summary>游戏大厅 HTTP 接口</summary>
/// <param name="service">业务服务。</param>
[PersistentAccountCommands, ApiController, Authorize, Route("api/games/lobby"), ResourcePermission("games-lobby")]
public sealed class GamesLobbyController(GamesService service) : ControllerBase
{
    /// <summary>游戏大厅：读取详情。</summary>
    /// <returns>操作结果。</returns>
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> Get(bool includeRecent = true) => ApiResponse<object>.Create(HttpContext, await service.Lobby(includeRecent));
}
