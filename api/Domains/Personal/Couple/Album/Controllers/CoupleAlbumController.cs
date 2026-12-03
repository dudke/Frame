// 页面路由 /personal/couple/album
using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Couple.Controllers;

/// <summary>
/// 共享空间album页面接口 保留原有关系及动作授权
/// </summary>
/// <param name="service">共享空间业务服务</param>
[ApiController, Authorize, Route("api/personal/couple"), ResourcePermission("couple")]
public sealed class CoupleAlbumController(CoupleService service) : ControllerBase
{
    /// <summary>按月读取共享回忆日历标记，游标逐批读取，不返回正文。</summary>
    [HttpGet("memory-calendar"), ResourceAction("read")]
    public async Task<ApiResponse<object>> MemoryCalendar([FromQuery] string from, [FromQuery] string until, [FromQuery] long? cursor = null)
        => ApiResponse<object>.Create(HttpContext, await service.MemoryCalendar(from, until, cursor));

    /// <summary>
    /// 回顾候选及已保存回忆册预览
    /// </summary>
    /// <param name="from">开始</param>
    /// <param name="until">结束</param>
    /// <param name="albumId">回忆册</param>
    /// <returns>安全收录项目</returns>
    [HttpGet("memories"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Memories([FromQuery] string from, [FromQuery] string until, [FromQuery] long? albumId = null) => ApiResponse<object>.Create(HttpContext, await service.Memories(from, until, albumId));
    /// <summary>
    /// 打印前重新检查导出动作权限与来源记录授权
    /// </summary>
    /// <param name="from">开始</param>
    /// <param name="until">结束</param>
    /// <param name="albumId">回忆册</param>
    /// <returns>可打印数据</returns>
    [HttpGet("memories/print"), ResourceAction("export")]
    public async Task<ApiResponse<object>> PrintMemories([FromQuery] string from, [FromQuery] string until, [FromQuery] long? albumId = null) => ApiResponse<object>.Create(HttpContext, await service.Memories(from, until, albumId));
}
