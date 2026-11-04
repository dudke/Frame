using API.Domains.Games.Services;
using API.Domains.Games.Dtos;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Games.Controllers;
/// <summary>游戏会话 HTTP 接口</summary>
/// <param name="service">业务服务。</param>
[PersistentAccountCommands, ApiController, Authorize, Route("api/games/sessions")]
public sealed class GameSessionsController(GamesService service) : ControllerBase
{
    // 服务层读取对局后按实际游戏分别验证 play 按钮 不接受客户端 owner 或权限前缀
    /// <summary>游戏会话：读取尚未结束的游戏会话。</summary>
    /// <param name="game">游戏编码。</param>
    /// <returns>操作结果。</returns>
    [HttpGet("{game}"), AuthenticatedOnly] public async Task<ApiResponse<object>> Active(string game) => ApiResponse<object>.Create(HttpContext, await service.Active(game));
    /// <summary>游戏会话：创建游戏会话。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost, AuthenticatedOnly] public async Task<ApiResponse<object>> Start(GameStartInput input) => ApiResponse<object>.Create(HttpContext, await service.Start(input));
    /// <summary>游戏会话：保存数据。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPut("{id:long}"), AuthenticatedOnly] public async Task<ApiResponse<object>> Save(long id, GameSaveInput input) => ApiResponse<object>.Create(HttpContext, await service.Save(id, input, false));
    /// <summary>游戏会话：结束游戏并保存成绩。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("{id:long}/finish"), AuthenticatedOnly] public async Task<ApiResponse<object>> Finish(long id, GameSaveInput input) => ApiResponse<object>.Create(HttpContext, await service.Save(id, input, true));
}
