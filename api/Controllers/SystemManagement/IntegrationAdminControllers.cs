using API.Entities;
using API.Infrastructure;
using API.Services;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Controllers;
/// <summary>
/// 邮件配置 附件 草稿与历史接口
/// </summary>
/// <param name="service">对应模块的业务服务</param>
/// <param name="storage">组织文件存储服务</param>
/// <param name="limits">框架容量及查询限制</param>
[ApiController, Authorize, Route("api/mail"), ResourcePermission("mail")]
public sealed class MailAdminController(MailAdminService service, IFileStorage storage, FrameworkOptions limits) : ControllerBase
{
    /// <summary>
    /// 校验上传大小及名称 将附件写入组织 Local 目录
    /// </summary>
    /// <param name="file">上传文件</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPost("attachments"), ResourceAction("write")]
    public async Task<ApiResponse<MailAttachment>> Upload(IFormFile file, CancellationToken ct)
    {
        if (file.Length <= 0 || file.Length > limits.MaxUploadBytes) throw new BusinessException("文件为空或超过上传限制", HttpStatusCode.RequestEntityTooLarge);
        var name = Path.GetFileName(file.FileName);
        if (name.Length > 200) throw new BusinessException("附件名称过长");
        await using var input = file.OpenReadStream();
        var stored = await storage.SaveAsync(input, name, ct);
        return ApiResponse<MailAttachment>.Create(HttpContext, new(stored.Key, name, stored.Length));
    }
    /// <summary>
    /// 下载当前组织附件 文件归属由存储层再次校验
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="name">名称</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>供客户端下载的文件流响应</returns>
    [HttpGet("attachments"), ResourceAction("read")]
    public async Task<IActionResult> Attachment(string key, string name, CancellationToken ct)
        => File(await storage.OpenReadAsync(key, ct), "application/octet-stream", Path.GetFileName(name));
    /// <summary>
    /// 读取当前组织配置 隐藏密码
    /// </summary>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpGet("config"), ResourceAction("read")] public async Task<ApiResponse<object>> Config() => ApiResponse<object>.Create(HttpContext, await service.ConfigAsync());
    /// <summary>
    /// 持久化当前组织配置 空密码保留原凭据
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPut("config"), ResourceAction("configure")] public async Task<ApiResponse<object>> Save(MailAccountInput input) { await service.SaveConfigAsync(input); return ApiResponse<object>.Create(HttpContext, null); }
    /// <summary>
    /// 测试已保存配置的连接
    /// </summary>
    /// <param name="ct">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPost("test"), ResourceAction("configure")] public async Task<ApiResponse<object>> Test(CancellationToken ct) { await service.TestAsync(ct); return ApiResponse<object>.Create(HttpContext, new { success = true }); }
    /// <summary>
    /// 分页查询草稿 支持公共字段查询 JSON
    /// </summary>
    /// <param name="page">页码 从一开始</param>
    /// <param name="pageSize">每页记录数</param>
    /// <param name="search">兼容的关键词筛选</param>
    /// <param name="filters">统一字段查询条件 JSON</param>
    /// <returns>包含分页记录 总数及请求链路标识的统一响应</returns>
    [HttpGet("drafts"), ResourceAction("read")] public async Task<ApiResponse<PageResponse<MailMessageRecord>>> Drafts(int page = 1, int pageSize = 20, string? search = null, string? filters = null) => ApiResponse<PageResponse<MailMessageRecord>>.Create(HttpContext, await service.DraftsAsync(page, pageSize, search, filters));
    /// <summary>
    /// 分页查询每次发送记录 支持公共字段查询
    /// </summary>
    /// <param name="page">页码 从一开始</param>
    /// <param name="pageSize">每页记录数</param>
    /// <param name="search">兼容的关键词筛选</param>
    /// <param name="success">发送结果筛选 为空时不限制</param>
    /// <param name="filters">统一字段查询条件 JSON</param>
    /// <returns>包含分页记录 总数及请求链路标识的统一响应</returns>
    [HttpGet("history"), ResourceAction("read")] public async Task<ApiResponse<PageResponse<MailDeliveryLog>>> History(int page = 1, int pageSize = 20, string? search = null, bool? success = null, string? filters = null) => ApiResponse<PageResponse<MailDeliveryLog>>.Create(HttpContext, await service.HistoryAsync(page, pageSize, search, success, filters));
    /// <summary>
    /// 读取邮件正文与附件引用
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpGet("messages/{id:long}"), ResourceAction("read")] public async Task<ApiResponse<MailMessageRecord>> Message(long id) => ApiResponse<MailMessageRecord>.Create(HttpContext, await service.DraftAsync(id));
    /// <summary>
    /// 保存草稿并校验附件的实际大小与组织归属
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <param name="id">记录主键</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPost("drafts"), ResourceAction("write")] public async Task<ApiResponse<MailMessageRecord>> SaveDraft(MailDraftInput input, long? id = null) => ApiResponse<MailMessageRecord>.Create(HttpContext, await service.SaveDraftAsync(id, input));
    /// <summary>
    /// 软删除可编辑草稿
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpDelete("drafts/{id:long}"), ResourceAction("write")] public async Task<ApiResponse<object>> Delete(long id) { await service.DeleteDraftAsync(id); return ApiResponse<object>.Create(HttpContext, null); }
    /// <summary>
    /// 发送已保存草稿并记录发送结果
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPost("drafts/{id:long}/send"), ResourceAction("send")] public async Task<ApiResponse<object>> SendDraft(long id, CancellationToken ct) { await service.SendDraftAsync(id, ct); return ApiResponse<object>.Create(HttpContext, null); }
}
/// <summary>
/// 组织 Redis 配置及基础测试接口
/// </summary>
/// <param name="service">对应模块的业务服务</param>
[ApiController, Authorize, Route("api/redis"), ResourcePermission("redis")]
public sealed class RedisAdminController(RedisAdminService service) : ControllerBase
{
    /// <summary>
    /// 查询当前组织连接测试历史
    /// </summary>
    /// <param name="page">页码</param>
    /// <param name="pageSize">每页数量</param>
    /// <param name="filters">统一字段查询条件</param>
    /// <returns>连接测试历史分页响应</returns>
    [HttpGet("history"), ResourceAction("test")]
    public async Task<ApiResponse<PageResponse<RedisConnectionLog>>> History(int page = 1, int pageSize = 20, string? filters = null) =>
        ApiResponse<PageResponse<RedisConnectionLog>>.Create(HttpContext, await service.HistoryAsync(page, pageSize, filters));

    /// <summary>
    /// 读取当前组织配置 隐藏密码
    /// </summary>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpGet("config"), ResourceAction("read")] public async Task<ApiResponse<object>> Config() => ApiResponse<object>.Create(HttpContext, await service.ConfigAsync());
    /// <summary>
    /// 持久化当前组织配置 空密码保留原凭据
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPut("config"), ResourceAction("configure")] public async Task<ApiResponse<object>> Save(RedisConfigInput input) { await service.SaveAsync(input); return ApiResponse<object>.Create(HttpContext, null); }
    /// <summary>
    /// 测试已保存配置的连接
    /// </summary>
    /// <param name="ct">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPost("test"), ResourceAction("test")] public async Task<ApiResponse<object>> Test(CancellationToken ct) => ApiResponse<object>.Create(HttpContext, await service.TestAsync(ct));
    /// <summary>
    /// 写入当前组织 Redis 测试键
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPost("values"), ResourceAction("test")] public async Task<ApiResponse<object>> Write(RedisValueInput input, CancellationToken ct) { await service.WriteAsync(input, ct); return ApiResponse<object>.Create(HttpContext, null); }
    /// <summary>
    /// 读取当前组织 Redis 测试键
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpGet("values"), ResourceAction("test")] public async Task<ApiResponse<object>> Read(string key, CancellationToken ct) => ApiResponse<object>.Create(HttpContext, await service.ReadAsync(key, ct));
}
