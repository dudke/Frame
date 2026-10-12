// 公共契约 响应 分页 查询及序列化
using System.Diagnostics;

namespace API.Tools.Common;
/// <summary>
/// 统一 JSON 响应结构 HTTP 状态码仍表达请求结果
/// </summary>
/// <typeparam name="T">业务数据类型</typeparam>
/// <param name="Code">HTTP 状态码</param>
/// <param name="Message">结果说明</param>
/// <param name="Data">业务数据</param>
/// <param name="TraceId">请求链路标识</param>
public record BaseResponse<T>(int Code, string Message, T? Data, string TraceId);

/// <summary>
/// API 响应构造器 继承统一基础响应 并补齐当前请求链路
/// </summary>
/// <typeparam name="T">业务数据类型</typeparam>
/// <param name="Code">HTTP 状态码</param>
/// <param name="Message">结果说明</param>
/// <param name="Data">业务数据</param>
/// <param name="TraceId">请求链路标识</param>
public sealed record ApiResponse<T>(int Code, string Message, T? Data, string TraceId) : BaseResponse<T>(Code, Message, Data, TraceId)
{
    #region 响应创建
    /// <summary>
    /// 创建响应
    /// </summary>
    /// <param name="context">当前 HTTP 上下文</param>
    /// <param name="data">业务数据</param>
    /// <param name="code">HTTP 状态码</param>
    /// <param name="message">结果描述</param>
    /// <returns>包含链路标识的响应</returns>
    public static ApiResponse<T> Create(HttpContext context, T? data, int code = 200, string message = "成功")
        => new(code, message, data, Activity.Current?.Id ?? context.TraceIdentifier);
    #endregion
}
