// 页面路由 /logs/audit-logs
// 页面路由 /logs/exception-logs
using API.Authentication.Services;
using API.Infrastructure;
using API.Common.Repositories;
using API.Domains.Logs.Entities;
using API.Tools.Common;

namespace API.Domains.Logs.Services;

/// <summary>
/// 基础设施日志查询与异常确认 复用组织和角色数据范围
/// </summary>
/// <param name="audits">业务审计仓储</param>
/// <param name="exceptions">异常日志仓储</param>
/// <param name="current">当前账号权限</param>
/// <param name="connections">主库日志连接</param>
/// <param name="unit">数据库工作单元。</param>
public sealed class InfrastructureLogService(IRepository<BusinessAuditLog> audits, IRepository<ExceptionLog> exceptions, CurrentUser current, DatabaseConnections connections, DatabaseUnitOfWork unit)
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
    /// <param name="acknowledged">确认状态 为空时读取全部</param>
    /// <returns>当前页记录 总数及分页信息</returns>
    public Task<PageResponse<ExceptionLog>> ExceptionsAsync(PageQuery input, bool? acknowledged = null)
    {
        if (acknowledged == true) return exceptions.PageAsync(input, x => x.AcknowledgedAt != null);
        if (acknowledged == false) return exceptions.PageAsync(input, x => x.AcknowledgedAt == null);
        return exceptions.PageAsync(input);
    }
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
    /// <summary>
    /// 确认可访问的异常 保留原日志且重复确认不覆盖确认人和时间
    /// </summary>
    /// <returns>已确认的日志索引</returns>
    /// <param name="ids">标识列表。</param>
    public async Task<object> AcknowledgeBatchAsync(long[] ids)
    {
        await current.RequireAsync("exception-logs:read");
        await current.RequireAsync("exception-logs:acknowledge");
        if(ids==null||ids.Length is <1 or >200||ids.Any(id=>id<=0))throw new BusinessException("查询参数无效");
        var selected=ids.Distinct().ToArray();
        return await unit.ExecuteAsync<object>(async()=>{
            // 所有记录先按单条相同的数据范围校验 任何越权记录都使本批事务回滚
            foreach(var id in selected)if(await exceptions.GetAsync(id)==null)throw new BusinessException("数据不存在或无权访问",HttpStatusCode.NotFound);
            var confirmed=await connections.Catalog.Updateable<ExceptionLog>().SetColumns(x=>new ExceptionLog{AcknowledgedAt=DateTime.UtcNow,AcknowledgedByUserId=current.Id})
                .Where(x=>selected.Contains(x.Id)&&!x.IsDeleted&&x.AcknowledgedAt==null).ExecuteCommandAsync();
            return new {confirmed,alreadyConfirmed=selected.Length-confirmed};
        },"exception-acknowledge:"+current.Id,catalog:true);
    }
    /// <summary>基础设施日志：确认异常已处理。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<ExceptionLog> AcknowledgeAsync(long id)
    {
        await current.RequireAsync("exception-logs:read");
        await current.RequireAsync("exception-logs:acknowledge");
        var row = await exceptions.GetAsync(id) ?? throw new BusinessException("数据不存在或无权访问", HttpStatusCode.NotFound);
        if (row.AcknowledgedAt.HasValue) return row;
        await connections.Catalog.Updateable<ExceptionLog>().SetColumns(x => new ExceptionLog
            { AcknowledgedAt = DateTime.UtcNow, AcknowledgedByUserId = current.Id })
            .Where(x => x.Id == row.Id && !x.IsDeleted && x.AcknowledgedAt == null).ExecuteCommandAsync();
        return await ExceptionAsync(id);
    }
}

