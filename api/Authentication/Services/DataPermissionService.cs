using API.Authentication.Entities;
using API.Common.Entities;
using API.Domains.Logs.Entities;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using API.Domains.SystemManagement.Repositories;
using API.Infrastructure;
using SqlSugar;
using System.Reflection;
using System.Linq.Expressions;
using API.Tools.Common;

namespace API.Authentication.Services;

/// <summary>
/// 数据权限统一入口 部门范围按账号当前归属计算 不扩大组织边界
/// </summary>
/// <param name="current">当前用户</param>
/// <param name="authorization">角色菜单来源</param>
/// <param name="connections">主库与组织库</param>
public sealed class DataPermissionService(CurrentUser current, AuthorizationRepository authorization, DatabaseConnections connections)
{
    /// <summary>
    /// 按业务资源复用当前请求的数据范围
    /// </summary>
    private readonly Dictionary<string, DataScope> scopes = new(StringComparer.Ordinal);
    /// <summary>
    /// 当前请求中已计算的主表可见记录标识
    /// </summary>
    private readonly Dictionary<Type, long[]> masterRows = new();
    /// <summary>
    /// 当前请求中本部门可访问用户标识
    /// </summary>
    private long[]? departmentUsers;
    /// <summary>
    /// 当前请求中部门及下级部门的可访问用户标识
    /// </summary>
    private long[]? descendantUsers;
    /// <summary>
    /// 主从实体关系注册表 仅保存结构元数据
    /// </summary>
    private static readonly Dictionary<Type, Type> Masters = new();
    /// <summary>
    /// 实体类型到业务权限资源的注册映射
    /// </summary>
    private static readonly Dictionary<Type, string> Resources = BuildResources();

    /// <summary>
    /// 构建需要数据范围的业务资源 管理配置及共享配置保持原有共享语义
    /// </summary>
    /// <returns>实体对应权限资源</returns>
    private static Dictionary<Type, string> BuildResources()
    {
        var result = new Dictionary<Type, string>
        {
            [typeof(User)] = "users", [typeof(OrganizationMember)] = "organization-members", [typeof(AuthSession)] = "sessions",
            [typeof(LoginLog)] = "login-logs", [typeof(OperationLog)] = "operation-logs",
            [typeof(BusinessAuditLog)] = "audit-logs", [typeof(ExceptionLog)] = "exception-logs"
        };
        foreach (var type in typeof(User).Assembly.GetTypes())
            if (type.GetCustomAttribute<GeneratedEntityAttribute>()?.EntityType is { } entity
                && !DatabaseFactory.IsShared(entity) && entity.GetCustomAttribute<SugarTable>() is { } table)
                result[entity] = table.TableName.Replace('_', '-');
        // 明细继承主表资源的数据范围 不依赖单独分配子表菜单
        foreach (var type in typeof(User).Assembly.GetTypes())
            if (type.GetCustomAttribute<GeneratedEntityAttribute>()?.EntityType is { } master && result.TryGetValue(master, out var resource))
                foreach (var contract in type.GetInterfaces().Where(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(IMasterDto<>)))
                    if (contract.GetGenericArguments()[0].GetCustomAttribute<GeneratedEntityAttribute>()?.EntityType is { } detail)
                    {
                        result[detail] = resource;
                        Masters[detail] = master;
                    }
        return result;
    }

    /// <summary>
    /// 只合并授予当前资源动作的有效角色 无角色默认仅本人
    /// </summary>
    /// <param name="resource">资源编码</param>
    /// <returns>允许的数据范围</returns>
    public async Task<DataScope> ScopeAsync(string resource)
    {
        if (current.IsAdministrator) return DataScope.Organization;
        if (scopes.TryGetValue(resource, out var cached)) return cached;
        var result = DataScope.Self;
        var roles = await current.RolesAsync();
        var granted = (await authorization.GrantedRoleIdsAsync(roles.Select(x => x.Id).ToArray(), resource)).ToHashSet();
        foreach (var role in roles)
        {
            if (!Enum.IsDefined(role.DataScope)) continue;
            if (granted.Contains(role.Id))
            {
                // 部门及下级是本部门的超集 数值顺序不代表范围大小
                if (role.DataScope == DataScope.Organization) { result = DataScope.Organization; break; }
                if (role.DataScope == DataScope.DepartmentTree || result == DataScope.DepartmentTree) result = DataScope.DepartmentTree;
                else if (role.DataScope == DataScope.Department) result = DataScope.Department;
            }
        }
        scopes[resource] = result;
        return result;
    }

    /// <summary>
    /// 查询入口统一添加行级权限 不让分页 详情 导入导出或下拉绕过
    /// </summary>
    /// <typeparam name="T">实体类型</typeparam>
    /// <param name="query">已有组织及删除过滤的查询</param>
    /// <returns>追加数据范围后的查询</returns>
    public async Task<ISugarQueryable<T>> ApplyAsync<T>(ISugarQueryable<T> query) where T : BaseEntity, new()
    {
        if (current.IsAdministrator || !Resources.TryGetValue(typeof(T), out var resource)) return query;
        var scope = await ScopeAsync(resource);
        if (typeof(T) == typeof(User))
        {
            var org = current.OrganizationId;
            query = query.Where(x => SqlFunc.Subqueryable<OrganizationMember>().Where(m => !m.IsDeleted && m.Enabled && m.OrganizationId == org && m.UserId == x.Id).Any());
        }
        if (scope == DataScope.Organization) return query;
        var ids = scope == DataScope.Self ? new[] { current.Id } : await UserIdsAsync(scope == DataScope.DepartmentTree);
        if (typeof(T) == typeof(User)) return query.Where(x => ids.Contains(x.Id));
        if (typeof(T) == typeof(OrganizationMember))
            return (ISugarQueryable<T>)(object)((ISugarQueryable<OrganizationMember>)(object)query).Where(x => ids.Contains(x.UserId));
        if (typeof(T) == typeof(AuthSession))
            return (ISugarQueryable<T>)(object)((ISugarQueryable<AuthSession>)(object)query).Where(x => ids.Contains(x.UserId));
        if (Masters.TryGetValue(typeof(T), out var master))
        {
            // 子表按主表归属授权 不能因为明细由其他人创建而丢失部分明细
            if (!masterRows.TryGetValue(master, out var masterIds))
            {
                var task = (Task<long[]>)GetType().GetMethod(nameof(MasterIdsAsync), BindingFlags.NonPublic | BindingFlags.Instance)!
                    .MakeGenericMethod(master).Invoke(this, [ids])!;
                masterIds = await task;
                masterRows[master] = masterIds;
            }
            var row = Expression.Parameter(typeof(T), "row");
            var masterId = Expression.Property(row, nameof(IDetailEntity.MasterId));
            var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(long)], Expression.Constant(masterIds), masterId);
            return query.Where(Expression.Lambda<Func<T, bool>>(contains, row));
        }
        if (typeof(T) == typeof(LoginLog) || typeof(T) == typeof(OperationLog))
        {
            var row = Expression.Parameter(typeof(T), "row");
            var userId = Expression.Property(row, nameof(LoginLog.UserId));
            var exists = Expression.Property(userId, nameof(Nullable<long>.HasValue));
            var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(long)],
                Expression.Constant(ids), Expression.Property(userId, nameof(Nullable<long>.Value)));
            return query.Where(Expression.Lambda<Func<T, bool>>(Expression.AndAlso(exists, contains), row));
        }
        return query.Where(x => x.CreatedByUserId.HasValue && ids.Contains(x.CreatedByUserId.Value));
    }

    /// <summary>
    /// 获取当前范围中的主表标识 明细继承主表的创建人归属
    /// </summary>
    /// <typeparam name="TMaster">生成主表</typeparam>
    /// <param name="users">允许的创建者</param>
    /// <returns>可访问主表标识</returns>
    private async Task<long[]> MasterIdsAsync<TMaster>(long[] users) where TMaster : BaseEntity, new()
    {
        var org = current.OrganizationId;
        return (await connections.Tenant.Queryable<TMaster>().Where(x => !x.IsDeleted && x.OrganizationId == org
            && x.CreatedByUserId.HasValue && users.Contains(x.CreatedByUserId.Value)).Select(x => x.Id).ToListAsync()).ToArray();
    }

    /// <summary>
    /// 读取部门成员 已删除账号的历史业务仍按其部门归属计算
    /// </summary>
    /// <param name="descendants">是否包含下级</param>
    /// <returns>允许的数据创建者</returns>
    private async Task<long[]> UserIdsAsync(bool descendants)
    {
        var cached = descendants ? descendantUsers : departmentUsers;
        if (cached is not null) return cached;
        var actor = await current.MemberAsync();
        var members = new[] { current.Id };
        if (actor?.DepartmentId is long departmentId)
        {
            var org = current.OrganizationId;
            var nodes = await connections.Tenant.Queryable<Department>()
                .Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == org).Take(current.Options.MaxTreeNodes + 1).ToListAsync();
            if (nodes.Count > current.Options.MaxTreeNodes) throw new BusinessException("部门树超出配置上限");
            if (nodes.Any(x => x.Id == departmentId))
            {
                var allowed = new HashSet<long> { departmentId };
                if (descendants)
                {
                    var children = nodes.Where(x => x.ParentId.HasValue).ToLookup(x => x.ParentId!.Value);
                    var queue = new Queue<long>();
                    queue.Enqueue(departmentId);
                    while (queue.TryDequeue(out var parent))
                        foreach (var child in children[parent]) if (allowed.Add(child.Id)) queue.Enqueue(child.Id);
                }
                var departments = allowed.ToArray();
                members = (await connections.Catalog.Queryable<OrganizationMember>().Where(x => x.OrganizationId == org
                    && x.DepartmentId.HasValue && departments.Contains(x.DepartmentId.Value)).Select(x => x.UserId).ToListAsync())
                    .Append(current.Id).Distinct().ToArray();
            }
        }
        if (descendants) descendantUsers = members;
        else departmentUsers = members;
        return members;
    }

    /// <summary>
    /// 拒绝授予调用者没有的数据范围
    /// </summary>
    /// <param name="resource">权限资源</param>
    /// <param name="requested">目标范围</param>
    /// <returns>校验任务</returns>
    public async Task EnsureGrantAsync(string resource, DataScope requested)
    {
        var allowed = await ScopeAsync(resource);
        if (allowed == DataScope.Organization || allowed == requested
            || allowed == DataScope.DepartmentTree && requested is DataScope.Department or DataScope.Self
            || allowed == DataScope.Department && requested == DataScope.Self) return;
        throw new BusinessException("不能授予超出自身的数据范围", HttpStatusCode.Forbidden);
    }

    /// <summary>
    /// 用户写入同时检查目标部门 避免把本人或其他账号转入无权访问的部门
    /// </summary>
    /// <param name="target">目标账号</param>
    /// <param name="previous">修改前账号 新增为空</param>
    /// <returns>校验任务</returns>
    public async Task EnsureUserTargetAsync(OrganizationMember target, OrganizationMember? previous)
    {
        var scope = await ScopeAsync("organization-members");
        if (scope == DataScope.Organization) return;
        if (scope == DataScope.Self)
        {
            if (previous is null || target.UserId != current.Id || previous.DepartmentId != target.DepartmentId)
                throw new BusinessException("仅本人数据范围不能创建其他账号或调整所属部门", HttpStatusCode.Forbidden);
            return;
        }
        var actor = await current.MemberAsync();
        if (target.DepartmentId is not long targetId || actor?.DepartmentId is not long actorId)
            throw new BusinessException("请先分配有效部门", HttpStatusCode.Forbidden);
        var org = current.OrganizationId;
        var nodes = await connections.Tenant.Queryable<Department>()
            .Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == org).Take(current.Options.MaxTreeNodes + 1).ToListAsync();
        if (nodes.Count > current.Options.MaxTreeNodes) throw new BusinessException("部门树超出配置上限");
        if (!nodes.Any(x => x.Id == actorId)) throw new BusinessException("当前部门不可用", HttpStatusCode.Forbidden);
        var allowed = new HashSet<long> { actorId };
        if (scope == DataScope.DepartmentTree)
        {
            var children = nodes.Where(x => x.ParentId.HasValue).ToLookup(x => x.ParentId!.Value);
            var queue = new Queue<long>();
            queue.Enqueue(actorId);
            while (queue.TryDequeue(out var parent))
                foreach (var child in children[parent]) if (allowed.Add(child.Id)) queue.Enqueue(child.Id);
        }
        if (!allowed.Contains(targetId)) throw new BusinessException("目标部门超出自身数据范围", HttpStatusCode.Forbidden);
    }
}
