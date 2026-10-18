using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Services;
using API.Domains.Logs.Entities;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Configuration.Controllers;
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
    /// 邮件发送动作受控上传附件 不要求通用文件或草稿维护权限
    /// </summary>
    /// <param name="file">发送附件</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>组织内文件引用</returns>
    [HttpPost("send/attachments"), ResourceAction("send")]
    public Task<ApiResponse<MailAttachment>> UploadForSend(IFormFile file, CancellationToken ct) => Upload(file, ct);
    /// <summary>
    /// 一次发送业务动作包含保存 校验附件和发送记录
    /// </summary>
    /// <param name="input">邮件内容与附件引用</param>
    /// <param name="ct">取消令牌</param>
    /// <param name="id">可选待发送草稿</param>
    /// <returns>发送完成的邮件标识</returns>
    [HttpPost("send"), ResourceAction("send")]
    public async Task<ApiResponse<long>> Send(MailDraftInput input, CancellationToken ct, long? id = null)
        => ApiResponse<long>.Create(HttpContext, await service.SendComposedAsync(input, ct, id));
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
    /// <param name="code">连接配置编码</param>
    [HttpGet("config"), ResourceAction("read")] public async Task<ApiResponse<object>> Config(string? code = null) => ApiResponse<object>.Create(HttpContext, await service.ConfigAsync(code));
    /// <summary>
    /// 持久化当前组织配置 空密码保留原凭据
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPut("config"), ResourceAction("configure")] public async Task<ApiResponse<object>> Save(MailAccountInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveConfigAsync(input));
    /// <summary>
    /// 测试已保存配置的连接
    /// </summary>
    /// <param name="ct">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    /// <param name="code">连接配置编码</param>
    [HttpPost("test"), ResourceAction("configure")] public async Task<ApiResponse<object>> Test(CancellationToken ct, string? code = null) { await service.TestAsync(ct, code); return ApiResponse<object>.Create(HttpContext, new { success = true }); }
    /// <summary>
    /// 获取已测试的组织邮件配置
    /// </summary>
    /// <returns>配置列表</returns>
    [HttpGet("accounts"), ResourceAction("read")] public async Task<ApiResponse<object>> Accounts() => ApiResponse<object>.Create(HttpContext, await service.AccountsAsync());
    /// <summary>
    /// 保存组织下次发送默认使用的配置
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <returns>选择结果</returns>
    [HttpPost("accounts/{code}/select"), ResourceAction("send")] public async Task<ApiResponse<object>> Select(string code) { await service.SelectAsync(code); return ApiResponse<object>.Create(HttpContext, null); }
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
    /// <param name="accountCode">发送账户配置编码</param>
    [HttpPost("drafts/{id:long}/send"), ResourceAction("send")] public async Task<ApiResponse<object>> SendDraft(long id, CancellationToken ct, string? accountCode = null) { await service.SendDraftAsync(id, ct, accountCode); return ApiResponse<object>.Create(HttpContext, null); }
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
    /// <param name="code">连接配置编码</param>
    [HttpGet("config"), ResourceAction("read")] public async Task<ApiResponse<object>> Config(string? code = null) => ApiResponse<object>.Create(HttpContext, await service.ConfigAsync(code));
    /// <summary>
    /// 持久化当前组织配置 空密码保留原凭据
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpPut("config"), ResourceAction("configure")] public async Task<ApiResponse<object>> Save(RedisConfigInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveAsync(input));
    /// <summary>
    /// 测试已保存配置的连接
    /// </summary>
    /// <param name="ct">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    /// <param name="code">连接配置编码</param>
    [HttpPost("test"), ResourceAction("test")] public async Task<ApiResponse<object>> Test(CancellationToken ct, string? code = null) => ApiResponse<object>.Create(HttpContext, await service.TestAsync(ct, code));
    /// <summary>
    /// 列出组织连接实体
    /// </summary>
    /// <returns>连接配置列表</returns>
    [HttpGet("accounts"), ResourceAction("read")] public async Task<ApiResponse<object>> Accounts() => ApiResponse<object>.Create(HttpContext, await service.AccountsAsync());
    /// <summary>
    /// 选择组织缓存默认连接
    /// </summary>
    /// <param name="code">连接配置编码</param>
    /// <returns>保存结果</returns>
    [HttpPost("accounts/{code}/select"), ResourceAction("configure")] public async Task<ApiResponse<object>> Select(string code) { await service.SelectAsync(code); return ApiResponse<object>.Create(HttpContext, null); }
    /// <summary>
    /// 写入当前组织 Redis 测试键
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    /// <param name="code">连接配置编码</param>
    [HttpPost("values"), ResourceAction("test")] public async Task<ApiResponse<object>> Write(RedisValueInput input, CancellationToken ct, string? code = null) { await service.WriteAsync(input, ct, code); return ApiResponse<object>.Create(HttpContext, null); }
    /// <summary>
    /// 读取当前组织 Redis 测试键
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    /// <param name="code">连接配置编码</param>
    [HttpGet("values"), ResourceAction("test")] public async Task<ApiResponse<object>> Read(string key, CancellationToken ct, string? code = null) => ApiResponse<object>.Create(HttpContext, await service.ReadAsync(key, ct, code));
}
