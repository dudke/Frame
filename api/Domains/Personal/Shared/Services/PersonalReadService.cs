// 页面路由 /personal/accounting/accounts
// 页面路由 /personal/accounting/categories
// 页面路由 /personal/accounting/currencies
// 页面路由 /personal/accounting/entries
// 页面路由 /personal/accounting/overview
// 页面路由 /personal/accounting/templates
// 页面路由 /personal/notes/entries
// 页面路由 /personal/notes/history
// 页面路由 /personal/notes/notebooks
using API.Authentication.Services;
using API.Domains.Personal.Repositories;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Mvc.Filters;

namespace API.Domains.Personal.Services;

/// <summary>
/// 请求内选择个人数据的读取对象 身份和所有写入归属始终保持操作者本人
/// </summary>
/// <param name="current">当前操作者</param>
/// <param name="access">启用账号读取边界</param>
/// <param name="http">请求上下文</param>
/// <param name="accountingMigration">记账迁移仓储。</param>
public sealed class PersonalReadService(CurrentUser current, PersonalViewerRepository access, IHttpContextAccessor http, AccountingMigrationRepository accountingMigration) : IAsyncActionFilter
{
    // 匿名认证接口也会解析此依赖 只在实际读取个人数据时访问认证身份
    private long? selectedUserId;
    /// <summary>
    /// 已校验的当前请求读取对象 未选择时使用本人
    /// </summary>
    public long UserId { get => selectedUserId ?? current.Id; private set => selectedUserId = value; }
    /// <summary>
    /// 是否正在只读查看他人
    /// </summary>
    public bool ViewingOthers => UserId != current.Id;
    /// <summary>
    /// 已完成校验的模块 同一请求不跨模块复用授权
    /// </summary>
    private string? validatedResource;

    /// <summary>
    /// 每个请求重新校验按钮权限及目标账号有效状态 并拒绝以他人视角写入
    /// </summary>
    /// <param name="resource">notes、accounting 或 games-records</param>
    /// <returns>读取对象校验任务</returns>
    public async Task SelectAsync(string resource)
    {
        if (validatedResource == resource) return;
        if (resource is "accounting" or "notes") await accountingMigration.EnsureReadyAsync();
        var context = http.HttpContext ?? throw new InvalidOperationException("缺少请求上下文");
        var raw = context.Request.Headers["X-Personal-User-Id"].ToString();
        var owner = current.Id;
        if (!string.IsNullOrEmpty(raw) && (!long.TryParse(raw, out owner) || owner <= 0)) throw new BusinessException("查看对象无效");
        if (owner != current.Id)
        {
            await current.RequireAsync(resource + ":view-others");
            if (!await access.UserAvailableAsync(owner)) throw new BusinessException("没有该操作的权限", HttpStatusCode.Forbidden);
            if (!HttpMethods.IsGet(context.Request.Method) && context.GetEndpoint()?.Metadata.GetMetadata<ReadOnlyQueryAttribute>() == null)
                throw new BusinessException("查看他人数据时仅允许只读操作", HttpStatusCode.Forbidden);
        }
        UserId = owner;
        validatedResource = resource;
    }

    /// <summary>
    /// 在个人空间业务执行前确定读取范围 保留原页面和按钮权限检查
    /// </summary>
    /// <param name="context">已授权的业务操作</param>
    /// <param name="next">后续业务</param>
    /// <returns>业务执行任务</returns>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var resource = context.ActionDescriptor.EndpointMetadata.OfType<ResourcePermissionAttribute>().First().Resource;
        await SelectAsync(resource);
        await next();
    }
}
