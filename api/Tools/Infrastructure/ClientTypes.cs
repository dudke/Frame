namespace API.Infrastructure;

/// <summary>
/// 客户端类型只划分会话和统计 不替代菜单与数据权限
/// </summary>
public static class ClientTypes
{
    /// <summary>
    /// 网页客户端
    /// </summary>
    public const string Web = "web";
    /// <summary>
    /// 微信小程序客户端
    /// </summary>
    public const string MiniProgram = "mini-program";
    /// <summary>
    /// 签名令牌中的客户端字段
    /// </summary>
    public const string Claim = "client_type";
    /// <summary>
    /// 匿名登录完成验证后供本次请求审计使用
    /// </summary>
    public const string ContextKey = "AuthenticatedClientType";
    /// <summary>
    /// 已认证请求优先使用服务端签发的类型 匿名请求仅按声明归类
    /// </summary>
    /// <param name="context">请求上下文</param>
    /// <returns>已知客户端或空值</returns>
    public static string From(HttpContext? context)
    {
        if (context is null) return "";
        var value = context.User.Identity?.IsAuthenticated == true
            ? context.User.FindFirst(Claim)?.Value ?? Web
            : context.Items[ContextKey] as string ?? context.Request.Headers["X-Client-Type"].ToString();
        return value is Web or MiniProgram ? value : Web;
    }
}
