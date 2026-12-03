using API.Domains.Games.Services;
using API.Domains.Games.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Games.Controllers;
/// <summary>游戏记录 HTTP 接口</summary>
/// <param name="service">业务服务。</param>
[PersistentAccountCommands, ApiController, Authorize, Route("api/games/records"), ResourcePermission("games-records")]
public sealed class GameRecordsController(GamesService service) : ControllerBase
{
    /// <summary>游戏记录：读取列表字段定义。</summary>
    /// <returns>操作结果。</returns>
    [HttpGet("fields"), ResourceAction("read")] public ApiResponse<object> Fields() => ApiResponse<object>.Create(HttpContext,API.Domains.Games.Repositories.GamesRepository.RecordFields);
    /// <summary>游戏记录：读取列表。</summary>
    /// <param name="page">页码。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="game">游戏编码。</param>
    /// <param name="result">游戏结果。</param>
    /// <param name="filters">筛选条件。</param>
    /// <returns>操作结果。</returns>
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<object>> List(int page = 1, int pageSize = 20, string? game = null, string? result = null, string? filters = null, bool? online = null) => ApiResponse<object>.Create(HttpContext, await service.Records(page, pageSize, game, result, filters, online));
    /// <summary>读取当前账号记录的棋谱详情。</summary>
    [HttpGet("{id:long}/replay"), ResourceAction("read")]
    public async Task<ApiResponse<GameReplayView>> Replay(long id)=>ApiResponse<GameReplayView>.Create(HttpContext,await service.Replay(id));
    /// <summary>游戏记录：删除记录。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/delete"), ResourceAction("delete")] public async Task<ApiResponse<object>> Delete(long id, GameDeleteInput input) => ApiResponse<object>.Create(HttpContext, await service.Delete(id, input));
}
