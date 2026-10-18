using API.Common.Repositories;
using API.Domains.Logs.Entities;
using API.Tools.Common;

namespace API.Domains.Logs.Services;

/// <summary>
/// 基础设施日志只读查询 复用组织和角色数据范围
/// </summary>
/// <param name="audits">业务审计仓储</param>
/// <param name="exceptions">异常日志仓储</param>
public sealed class InfrastructureLogService(IRepository<BusinessAuditLog> audits, IRepository<ExceptionLog> exceptions)
{
    /// <summary>
    /// 按公共查询和数据权限分页读取业务审计
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>当前页记录 总数及分页信息</returns>
    public Task<PageResponse<BusinessAuditLog>> AuditsAsync(PageQuery input) => audits.PageAsync(input);
    /// <summary>
    /// 按公共查询和数据权限分页读取异常索引
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>当前页记录 总数及分页信息</returns>
    public Task<PageResponse<ExceptionLog>> ExceptionsAsync(PageQuery input) => exceptions.PageAsync(input);
    /// <summary>
    /// 读取有权限的审计详情 不存在时返回业务错误
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<BusinessAuditLog> AuditAsync(long id) => await audits.GetAsync(id) ?? throw new BusinessException("审计日志不存在", HttpStatusCode.NotFound);
    /// <summary>
    /// 读取有权限的异常详情 不存在时返回业务错误
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<ExceptionLog> ExceptionAsync(long id) => await exceptions.GetAsync(id) ?? throw new BusinessException("异常日志不存在", HttpStatusCode.NotFound);
}
