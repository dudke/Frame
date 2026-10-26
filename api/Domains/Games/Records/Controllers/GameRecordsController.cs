using API.Domains.Games.Services;
using API.Domains.Games.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Games.Controllers;
[PersistentAccountCommands, ApiController, Authorize, Route("api/games/records"), ResourcePermission("games-records")]
public sealed class GameRecordsController(GamesService service) : ControllerBase
{
    [HttpGet("fields"), ResourceAction("read")] public ApiResponse<object> Fields() => ApiResponse<object>.Create(HttpContext,API.Domains.Games.Repositories.GamesRepository.RecordFields);
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List(int page = 1, int pageSize = 20, string? game = null, string? result = null, string? filters = null) => ApiResponse<object>.Create(HttpContext, await service.Records(page, pageSize, game, result, filters));
    [HttpPost("{id:long}/delete"), ResourceAction("delete")] public async Task<ApiResponse<object>> Delete(long id, GameDeleteInput input) => ApiResponse<object>.Create(HttpContext, await service.Delete(id, input));
}
