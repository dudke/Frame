using API.Common;
using API.Entities;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace API.Controllers;
/// <summary>
/// 操作日志查询 目前项目尚未接入登录认证
/// </summary>
/// <param name="db">当前请求使用的数据库客户端</param>
[ApiController]
[Route("api/operation-logs")]
[ProducesResponseType<ApiResponse<object>>(StatusCodes.Status500InternalServerError)]
public sealed class OperationLogsController(ISqlSugarClient db) : ControllerBase
{
    #region 日志查询
    /// <summary>
    /// 查询最近 100 条操作日志
    /// </summary>
    /// <returns>包含执行者 耗时和结果的统一响应</returns>
    [HttpGet]
    public async Task<ApiResponse<List<OperationLog>>> GetAsync()
    {
        var logs = await db.Queryable<OperationLog>().Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
        return ApiResponse<List<OperationLog>>.Create(HttpContext, logs);
    }
    #endregion
}
