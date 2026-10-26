// 页面路由 /configuration/service-files
using API.Domains.Configuration.ServiceFiles.Dtos;
using API.Domains.Configuration.ServiceFiles.Services;
using API.Infrastructure;
using API.Authentication.Services;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Configuration.ServiceFiles.Controllers;

/// <summary>
/// 服务文件维护入口 浏览和下载使用独立菜单按钮权限
/// </summary>
/// <param name="service">文件浏览下载业务</param>
/// <param name="current">下载动作的当前授权上下文</param>
[ApiController, Authorize, Route("api/configuration/service-files")]
public sealed class ServiceFilesController(ServiceFilesService service, CurrentUser current) : ControllerBase
{
    /// <summary>
    /// 读取当前组织目录及每层空间大小
    /// </summary>
    /// <param name="path">组织根内路径</param>
    /// <param name="token">取消令牌</param>
    /// <returns>当前层条目</returns>
    [HttpGet, Permission("service-files:read")]
    public ApiResponse<List<ServiceFileEntry>> List([FromQuery] string path = "", CancellationToken token = default)
        => ApiResponse<List<ServiceFileEntry>>.Create(HttpContext, service.List(path, token));

    /// <summary>
    /// 下载文件或目录压缩包
    /// </summary>
    /// <param name="path">组织根内路径</param>
    /// <param name="token">取消令牌</param>
    /// <returns>文件下载响应</returns>
    [HttpGet("download"), Permission("service-files:download")]
    public async Task<IActionResult> Download([FromQuery] string path = "", CancellationToken token = default)
    {
        await current.RequireAsync("service-files:read");
        var file = await service.DownloadAsync(path, token);
        return File(file.Content, "application/octet-stream", file.Name);
    }
}
