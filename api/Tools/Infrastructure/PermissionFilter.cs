using API.Authentication.Services;
// 基础设施 服务注册 数据库连接与请求管道
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace API.Infrastructure;
/// <summary>
/// 标记模块的权限编码前缀
/// </summary>
/// <param name="resource">模块名称</param>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ResourcePermissionAttribute(string resource) : Attribute
{
    /// <summary>
    /// 权限前缀
    /// </summary>
    public string Resource { get; } = resource;
}
/// <summary>
/// 标记专用接口权限
/// </summary>
/// <param name="code">完整权限编码</param>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PermissionAttribute(string code) : Attribute
{
    /// <summary>
    /// 权限编码
    /// </summary>
    public string Code { get; } = code;
}
/// <summary>
/// 标记通用接口的模块动作 与控制器权限前缀组成完整权限
/// </summary>
/// <param name="action">动作编码</param>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ResourceActionAttribute(string action) : Attribute
{
    /// <summary>
    /// 模块动作
    /// </summary>
    public string Action { get; } = action;
}
/// <summary>
/// 明确声明只需登录 适用于本人资料 修改本人密码及退出接口
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AuthenticatedOnlyAttribute : Attribute;
/// <summary>
/// 接口权限过滤器 在业务调用前拒绝无权限请求
/// </summary>
/// <param name="current">当前用户权限</param>
public sealed class PermissionFilter(CurrentUser current) : IAsyncAuthorizationFilter
{
    /// <summary>
    /// 进入业务之前检查接口权限
    /// </summary>
    /// <param name="context">授权过滤上下文</param>
    /// <returns>操作结果或完成任务</returns>
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return;
        if (context.HttpContext.User.Identity?.IsAuthenticated != true) return;
        var resource = context.ActionDescriptor.EndpointMetadata.OfType<ResourcePermissionAttribute>().FirstOrDefault();
        var explicitCode = context.ActionDescriptor.EndpointMetadata.OfType<PermissionAttribute>().FirstOrDefault()?.Code;
        var action = context.ActionDescriptor.EndpointMetadata.OfType<ResourceActionAttribute>().FirstOrDefault()?.Action;
        // 模块内的新接口必须显式声明动作 漏配不能自动获得查询权限
        var code = explicitCode ?? (resource is not null && action is not null ? resource.Resource + ":" + action : null);
        var authenticatedOnly = context.ActionDescriptor.EndpointMetadata.OfType<AuthenticatedOnlyAttribute>().Any();
        if ((code is null && (resource is not null || !authenticatedOnly)) || (code is not null && !await current.CanAsync(code)))
            context.Result = new ObjectResult(ApiResponse<object>.Create(context.HttpContext, null, (int)HttpStatusCode.Forbidden, "没有该操作的权限")) { StatusCode = (int)HttpStatusCode.Forbidden };
    }
}
