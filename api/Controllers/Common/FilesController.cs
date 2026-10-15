using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// 私有文件接口 文件键包含组织标识
/// </summary>
/// <param name="storage">组织文件存储服务</param>
/// <param name="limits">框架容量及查询限制</param>
[ApiController, Authorize, Route("api/files"), ResourcePermission("files")]
public sealed class FilesController(IFileStorage storage, FrameworkOptions limits) : ControllerBase
{
    [HttpPost, ResourceAction("create")]
    /// <summary>
    /// 校验上传大小后写入 Local 存储 返回组织文件键
    /// </summary>
    /// <param name="file">上传文件</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    public async Task<ApiResponse<StoredFile>> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length <= 0 || file.Length > limits.MaxUploadBytes) throw new BusinessException("文件为空或超过上传限制", HttpStatusCode.RequestEntityTooLarge);
        await using var input = file.OpenReadStream();
        return ApiResponse<StoredFile>.Create(HttpContext, await storage.SaveAsync(input, file.FileName, cancellationToken));
    }
    [HttpGet, ResourceAction("read")]
    /// <summary>
    /// 下载当前组织的私有文件 返回流由框架释放
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>供客户端下载的文件流响应</returns>
    public async Task<IActionResult> Download([FromQuery] string key, CancellationToken cancellationToken)
        => File(await storage.OpenReadAsync(key, cancellationToken), "application/octet-stream", Path.GetFileName(key));
    [HttpDelete, ResourceAction("delete")]
    /// <summary>
    /// 校验组织文件键后删除本地文件
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    public async Task<ApiResponse<object>> Delete([FromQuery] string key, CancellationToken cancellationToken)
    {
        await storage.DeleteAsync(key, cancellationToken);
        return ApiResponse<object>.Create(HttpContext, null);
    }
}
