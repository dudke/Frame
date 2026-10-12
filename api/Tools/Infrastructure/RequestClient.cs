using System.Net;
namespace API.Infrastructure;

/// <summary>
/// 只读取服务器验证后的连接地址 不直接信任任意客户端转发头
/// </summary>
public static class RequestClient
{
    /// <summary>
    /// 读取经过可信代理中间件处理的连接 IP 将映射 IPv4 地址规范化
    /// </summary>
    /// <param name="context">当前请求或任务执行上下文</param>
    /// <returns>处理后的字符串</returns>
    public static string Ip(HttpContext? context)
    {
        var ip = context?.Connection.RemoteIpAddress;
        if (ip is null) return "";
        if (IPAddress.IsLoopback(ip)) return "127.0.0.1";
        return ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4().ToString() : ip.ToString();
    }
    /// <summary>
    /// 读取并截断客户端 User Agent 供登录及异常日志记录
    /// </summary>
    /// <param name="context">当前请求或任务执行上下文</param>
    /// <returns>处理后的字符串</returns>
    public static string UserAgent(HttpContext? context)
    {
        var value = context?.Request.Headers.UserAgent.ToString() ?? "";
        return value[..Math.Min(value.Length, 1000)];
    }
}
