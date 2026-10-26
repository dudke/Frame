// 公共基础复用 业务规则
using API.Tools.Common;

namespace API.Common.Services;
/// <summary>
/// 请求内的数据边界 仅认证校验与初始化服务可以建立上下文
/// </summary>
public sealed class OrganizationContext
{
    /// <summary>
    /// 令牌登录组织 与本次管理请求的目标组织分离
    /// </summary>
    public long? LoginOrganizationId { get; private set; }
    /// <summary>
    /// 平台管理员只读查询的全部启用组织
    /// </summary>
    public long[]? AllOrganizationIds { get; private set; }
    /// <summary>
    /// 组织管理服务完成校验后选择本次请求目标 不改变令牌
    /// </summary>
    /// <param name="id">目标组织</param>
    /// <param name="databaseName">可信组织库</param>
    internal void SelectManagementTarget(long id, string databaseName)
    {
        Id = id;
        DatabaseName = databaseName;
    }
    /// <summary>
    /// 设置已验证的平台管理员只读范围
    /// </summary>
    /// <param name="ids">启用组织</param>
    internal void SelectAll(long[] ids) => AllOrganizationIds = ids;
    /// <summary>
    /// 本次请求经过验证的组织 普通业务请求始终等于登录组织
    /// </summary>
    public long? Id { get; private set; }
    /// <summary>
    /// 请求目标数据库名 仅从主库组织目录读取
    /// </summary>
    public string? DatabaseName { get; private set; }
    /// <summary>
    /// 管理员可访问全部组织 普通账号强制隔离
    /// </summary>
    public bool IsAdministrator { get; private set; }
    /// <summary>
    /// 读取已验证组织 没有上下文时拒绝业务数据库访问
    /// </summary>
    public long RequiredId => Id ?? throw new BusinessException("请先选择组织并登录", HttpStatusCode.Unauthorized);
    /// <summary>账号会话不建立组织库上下文，组织业务仍必须读取 RequiredId。</summary>
    internal void EstablishAccount(bool administrator)
    {
        if (Id != null) throw new InvalidOperationException("请求中不能切换账号与组织上下文");
        IsAdministrator = administrator;
    }
    /// <summary>
    /// 在身份验证通过后建立请求内上下文
    /// </summary>
    /// <param name="id">组织标识</param>
    /// <param name="administrator">数据库中的管理员状态</param>
    /// <param name="databaseName">主库记录的组织库名</param>
    internal void Establish(long id, bool administrator, string databaseName)
    {
        if (id <= 0) throw new BusinessException("组织无效", HttpStatusCode.Unauthorized);
        if (string.IsNullOrWhiteSpace(databaseName)) throw new BusinessException("组织数据库尚未初始化", HttpStatusCode.ServiceUnavailable);
        if (Id.HasValue && (Id != id || DatabaseName != databaseName)) throw new InvalidOperationException("请求中不能切换组织数据库");
        Id = id;
        LoginOrganizationId ??= id;
        DatabaseName = databaseName;
        IsAdministrator = administrator;
    }
}
