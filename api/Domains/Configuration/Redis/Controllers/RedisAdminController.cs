// 页面路由 /configuration/redis
using API.Domains.Configuration.Dtos;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Services;
using API.Domains.Logs.Entities;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Configuration.Controllers;

/// <summary>
/// 组织 Redis 配置及基础测试接口
/// </summary>
/// <param name="service">对应模块的业务服务</param>
[ApiController, Authorize, Route("api/redis"), ResourcePermission("redis")]
public sealed class RedisAdminController(RedisAdminService service) : ControllerBase
{
    [HttpGet("browse"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Browse(string code, ulong cursor, CancellationToken token) => ApiResponse<object>.Create(HttpContext, await service.BrowseAsync(code, cursor, token));
    [HttpGet("browse/value"), ResourceAction("read")]
    public async Task<ApiResponse<object>> BrowseValue(string code, string key, CancellationToken token) => ApiResponse<object>.Create(HttpContext, await service.BrowseValueAsync(code, key, token));
    /// <summary>应用全局缓存的只读连接状态，与组织维护页的手动写入测试分开。</summary>
    [HttpGet("status"), ResourceAction("read")]
    public async Task<ApiResponse<RedisRuntimeSnapshot>> Status([FromServices] RedisRuntimeStatus runtime, CancellationToken token)
        => ApiResponse<RedisRuntimeSnapshot>.Create(HttpContext, await runtime.SnapshotAsync(token));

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
