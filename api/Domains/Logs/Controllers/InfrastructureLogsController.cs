using API.Domains.Logs.Entities;
using API.Domains.Logs.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Logs.Controllers;

/// <summary>
/// 只读业务审计 沿用通用仓储的组织和行权限过滤
/// </summary>
/// <param name="service">对应模块的业务服务</param>
[ApiController, Authorize, Route("api/audit-logs"), ResourcePermission("audit-logs")]
public sealed class AuditLogsController(InfrastructureLogService service) : ControllerBase
{
    /// <summary>
    /// 读取当前权限范围内的日志详情
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpGet("{id:long}"), ResourceAction("read")]
    public async Task<ApiResponse<BusinessAuditLog>> Get(long id) => ApiResponse<BusinessAuditLog>.Create(HttpContext, await service.AuditAsync(id));
    /// <summary>
    /// 分页读取日志 列表与公共字段条件使用相同查询链路
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>包含分页记录 总数及请求链路标识的统一响应</returns>
    [HttpGet, ResourceAction("read")]
    public async Task<ApiResponse<PageResponse<BusinessAuditLog>>> Page([FromQuery] PageQuery input)
        => ApiResponse<PageResponse<BusinessAuditLog>>.Create(HttpContext, await service.AuditsAsync(input));
    /// <summary>
    /// 返回统一查询所需的中文字段元数据
    /// </summary>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    [HttpGet("fields"), ResourceAction("read")]
    public ApiResponse<FieldDefinition[]> Fields() => ApiResponse<FieldDefinition[]>.Create(HttpContext, FieldCatalog.For(typeof(BusinessAuditLog)));
}

/// <summary>
/// 异常只返回索引 不公开堆栈 连接串和异常原文
/// </summary>
/// <param name="service">对应模块的业务服务</param>
[ApiController, Authorize, Route("api/exception-logs"), ResourcePermission("exception-logs")]
public sealed class ExceptionLogsController(InfrastructureLogService service) : ControllerBase
{
    /// <summary>
    /// 读取当前权限范围内的日志详情
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>包含业务结果和请求链路标识的统一响应</returns>
    [HttpGet("{id:long}"), ResourceAction("read")]
    public async Task<ApiResponse<ExceptionLog>> Get(long id) => ApiResponse<ExceptionLog>.Create(HttpContext, await service.ExceptionAsync(id));
    /// <summary>
    /// 分页读取日志 列表与公共字段条件使用相同查询链路
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <param name="acknowledged">确认状态 为空时读取全部</param>
    /// <returns>包含分页记录 总数及请求链路标识的统一响应</returns>
    [HttpGet, ResourceAction("read")]
    public async Task<ApiResponse<PageResponse<ExceptionLog>>> Page([FromQuery] PageQuery input, [FromQuery] bool? acknowledged = null)
        => ApiResponse<PageResponse<ExceptionLog>>.Create(HttpContext, await service.ExceptionsAsync(input, acknowledged));
    /// <summary>
    /// 确认异常告警 确认后不再计入工作台待确认数量
    /// </summary>
    /// <param name="id">异常标识</param>
    /// <returns>确认结果</returns>
    [HttpPost("{id:long}/acknowledge"), ResourceAction("acknowledge")]
    public async Task<ApiResponse<ExceptionLog>> Acknowledge(long id)
        => ApiResponse<ExceptionLog>.Create(HttpContext, await service.AcknowledgeAsync(id));
    /// <summary>
    /// 返回统一查询所需的中文字段元数据
    /// </summary>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    [HttpGet("fields"), ResourceAction("read")]
    public ApiResponse<FieldDefinition[]> Fields() => ApiResponse<FieldDefinition[]>.Create(HttpContext, FieldCatalog.For(typeof(ExceptionLog)));
}
