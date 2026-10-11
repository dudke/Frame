// 公共基础复用 业务规则
using API.Common;
namespace API.Services;
/// <summary>
/// 请求内的数据边界 仅认证校验与初始化服务可以建立上下文
/// </summary>
public sealed class OrganizationContext
{
    /// <summary>
    /// 登录选择的组织
    /// </summary>
    public long? Id { get; private set; }
    /// <summary>
    /// 登录时固定的数据库名 仅从主库组织目录读取
    /// </summary>
    public string? DatabaseName { get; private set; }
    /// <summary>
    /// 管理员可访问全部组织 普通账号强制隔离
    /// </summary>
    public bool IsAdministrator { get; private set; }
    /// <summary>
    /// 读取已验证组织 没有上下文时拒绝业务数据库访问
    /// </summary>
    public long RequiredId => Id ?? throw new BusinessException("请先选择组织并登录", 401);
    /// <summary>
    /// 在身份验证通过后建立请求内上下文
    /// </summary>
    /// <param name="id">组织标识</param>
    /// <param name="administrator">数据库中的管理员状态</param>
    /// <param name="databaseName">主库记录的组织库名</param>
    internal void Establish(long id, bool administrator, string databaseName)
    {
        if (id <= 0) throw new BusinessException("组织无效", 401);
        if (string.IsNullOrWhiteSpace(databaseName)) throw new BusinessException("组织数据库尚未初始化", 503);
        if (Id.HasValue && (Id != id || DatabaseName != databaseName)) throw new InvalidOperationException("请求中不能切换组织数据库");
        Id = id;
        DatabaseName = databaseName;
        IsAdministrator = administrator;
    }
}
