using API.Authentication.Entities;
using API.Authentication.Services;
using API.Common.Entities;
using API.Common.Services;
using API.Domains.Logs.Entities;
using API.Domains.Platform.Entities;
// 公共基础复用 持久化边界
using Npgsql;
using API.Infrastructure;
using SqlSugar;
using System.Linq.Expressions;
using API.Tools.Common;

namespace API.Common.Repositories;
#region 仓储边界
/// <summary>
/// 业务仓储 统一排除软删除行 不暴露数据库客户端
/// </summary>
/// <typeparam name="T">数据库实体类型</typeparam>
public interface IRepository<T> where T : BaseEntity, new()
{
    /// <summary>
    /// 读取单行
    /// </summary>
    /// <param name="id">主键</param>
    /// <param name="scope">数据范围条件</param>
    /// <returns>未删除且有权读取的实体</returns>
    Task<T?> GetAsync(long id, Expression<Func<T, bool>>? scope = null);
    /// <summary>
    /// 检查是否存在未删除的数据 无需加载实体列表
    /// </summary>
    /// <param name="scope">筛选条件</param>
    /// <returns>是否存在</returns>
    Task<bool> AnyAsync(Expression<Func<T, bool>>? scope = null);
    /// <summary>
    /// 查询列表
    /// </summary>
    /// <param name="scope">业务和权限过滤</param>
    /// <param name="limit">最多返回数量</param>
    /// <returns>未删除的数据</returns>
    Task<List<T>> ListAsync(Expression<Func<T, bool>>? scope = null, int? limit = null);
    /// <summary>
    /// 在数据权限范围内投影有限选项 不加载完整实体
    /// </summary>
    /// <param name="scope">业务和权限过滤</param>
    /// <param name="selector">必要选项字段</param>
    /// <param name="page">页码</param>
    /// <param name="pageSize">每页数量</param>
    /// <typeparam name="TResult">投影结果</typeparam>
    /// <returns>当前页选项</returns>
    Task<List<TResult>> SelectPageAsync<TResult>(Expression<Func<T, bool>> scope, Expression<Func<T, TResult>> selector, int page, int pageSize);
    /// <summary>
    /// 分页查询
    /// </summary>
    /// <param name="input">分页入参</param>
    /// <param name="scope">数据范围条件</param>
    /// <returns>分页实体</returns>
    Task<PageResponse<T>> PageAsync(PageQuery input, Expression<Func<T, bool>>? scope = null);
    /// <summary>
    /// 新增实体
    /// </summary>
    /// <param name="entity">待保存实体</param>
    /// <returns>保存任务</returns>
    Task InsertAsync(T entity);
    /// <summary>
    /// 更新实体
    /// </summary>
    /// <param name="entity">现有实体</param>
    /// <returns>保存任务</returns>
    Task UpdateAsync(T entity);
    /// <summary>
    /// 软删除 永远不执行物理删除
    /// </summary>
    /// <param name="entity">现有实体</param>
    /// <returns>删除任务</returns>
    Task SoftDeleteAsync(T entity);
}
/// <summary>
/// SqlSugar 仓储实现 查询排序固定避免分页重复
/// </summary>
/// <typeparam name="T">实体类型</typeparam>
/// <param name="connections">请求数据库连接边界</param>
/// <param name="http">当前请求身份</param>
/// <param name="organization">强制组织边界</param>
/// <param name="options">分页查询配置</param>
/// <param name="dataPermissions">统一行级数据范围</param>
public sealed class BaseRepository<T>(DatabaseConnections connections, IHttpContextAccessor http, OrganizationContext organization, FrameworkOptions options, DataPermissionService dataPermissions) : IRepository<T> where T : BaseEntity, new()
{
    /// <summary>
    /// 按当前实体或组织上下文取得数据库连接
    /// </summary>
    private SqlSugarClient db => connections.For(typeof(T));
    /// <summary>
    /// 需要规范为 UTC 的实体时间属性 元数据按实体类型复用
    /// </summary>
    private static readonly System.Reflection.PropertyInfo[] UtcProperties = typeof(T).GetProperties()
        .Where(x => x.CanRead && x.CanWrite && (x.PropertyType == typeof(DateTime) || x.PropertyType == typeof(DateTime?))).ToArray();
    #region 查询与保存
    /// <summary>
    /// 只检查符合条件的数据是否存在
    /// </summary>
    /// <param name="scope">筛选条件</param>
    /// <returns>是否存在</returns>
    public async Task<bool> AnyAsync(Expression<Func<T, bool>>? scope = null) => await (await QueryAsync(scope)).AnyAsync();
    /// <summary>
    /// 创建强制排除软删除的查询
    /// </summary>
    /// <param name="scope">附加过滤</param>
    /// <returns>内部查询对象</returns>
    private async Task<ISugarQueryable<T>> QueryAsync(Expression<Func<T, bool>>? scope)
    {
        var organizationId = organization.RequiredId;
        var query = db.Queryable<T>().Where(x => !x.IsDeleted);
        if (!DatabaseFactory.IsShared(typeof(T)) && typeof(T) != typeof(Organization))
        {
            if (organization.AllOrganizationIds is { } ids && (typeof(T) == typeof(LoginLog) || typeof(T) == typeof(AuthSession) || typeof(T) == typeof(ExceptionLog)))
                query = typeof(T) == typeof(LoginLog) || typeof(T) == typeof(ExceptionLog)
                    ? query.Where(x => !x.OrganizationId.HasValue || ids.Contains(x.OrganizationId.Value))
                    : query.Where(x => x.OrganizationId.HasValue && ids.Contains(x.OrganizationId.Value));
            else if (typeof(T) == typeof(ExceptionLog) && organization.IsAdministrator && organizationId == organization.LoginOrganizationId)
                query = query.Where(x => x.OrganizationId == organizationId || !x.OrganizationId.HasValue);
            else query = query.Where(x => x.OrganizationId == organizationId);
        }
        else if (typeof(T) == typeof(Organization) && !organization.IsAdministrator)
            query = query.Where(x => x.Id == organizationId);
        else if (typeof(T) == typeof(Organization) && http.HttpContext?.Request.Headers.ContainsKey("X-Organization-Id") == true)
            query = query.Where(x => x.Id == organizationId);
        if (typeof(T) == typeof(API.Domains.SystemManagement.Entities.User))
            query = query.Where(x => SqlFunc.Subqueryable<API.Domains.OrganizationManagement.Entities.OrganizationMember>()
                .Where(m => !m.IsDeleted && m.OrganizationId == organizationId && m.UserId == x.Id).Any());
        query = await dataPermissions.ApplyAsync(query);
        return scope is null ? query : query.Where(scope);
    }
    /// <summary>
    /// 按主键及数据范围读取未删除实体
    /// </summary>
    /// <param name="id">主键</param>
    /// <param name="scope">数据范围过滤条件</param>
    /// <returns>操作结果或完成任务</returns>
    public async Task<T?> GetAsync(long id, Expression<Func<T, bool>>? scope = null)
        => NormalizeUtc(await (await QueryAsync(scope)).Where(x => x.Id == id).FirstAsync());
    /// <summary>
    /// 读取未删除实体列表并统一时间格式
    /// </summary>
    /// <param name="scope">数据范围过滤条件</param>
    /// <param name="limit">返回数量上限</param>
    /// <returns>操作结果或完成任务</returns>
    public async Task<List<T>> ListAsync(Expression<Func<T, bool>>? scope = null, int? limit = null)
    {
        var rows = await (await QueryAsync(scope)).OrderByDescending(x => x.CreatedAt).OrderBy(x => x.Id).Take(limit ?? options.MaxPageSize).ToListAsync();
        foreach (var row in rows) NormalizeUtc(row);
        return rows;
    }
    /// <summary>
    /// 复用组织与行级权限后在数据库投影并分页
    /// </summary>
    /// <param name="scope">数据范围过滤</param>
    /// <param name="selector">必要字段</param>
    /// <param name="page">页码</param>
    /// <param name="pageSize">每页数量</param>
    /// <typeparam name="TResult">投影结果</typeparam>
    /// <returns>当前页选项</returns>
    public async Task<List<TResult>> SelectPageAsync<TResult>(Expression<Func<T, bool>> scope, Expression<Func<T, TResult>> selector, int page, int pageSize)
    {
        new PageQuery { Page = page, PageSize = pageSize }.EnsureValid();
        if (pageSize > options.MaxPageSize) throw new BusinessException("每页不能超过 {0} 条", HttpStatusCode.BadRequest, options.MaxPageSize);
        return await (await QueryAsync(scope)).OrderBy(x => x.Id).Select(selector).ToPageListAsync(page, pageSize);
    }
    /// <summary>
    /// 执行过滤 分页和时间规范化
    /// </summary>
    /// <param name="input">模块业务入参</param>
    /// <param name="scope">数据范围过滤条件</param>
    /// <returns>操作结果或完成任务</returns>
    public async Task<PageResponse<T>> PageAsync(PageQuery input, Expression<Func<T, bool>>? scope = null)
    {
        input.EnsureValid();
        var query = await QueryAsync(scope);
        if (input.PageSize > options.MaxPageSize) throw new BusinessException("每页不能超过 {0} 条", HttpStatusCode.BadRequest, options.MaxPageSize);
        var predicate = FieldCatalog.Predicate<T>(input.Filters, options);
        if (predicate is not null) query = query.Where(predicate);
        RefAsync<int> count = 0;
        var rows = await query.OrderByDescending(x => x.CreatedAt).OrderBy(x => x.Id)
            .ToPageListAsync(input.Page, input.PageSize, count);
        foreach (var row in rows) NormalizeUtc(row);
        return new(rows, count.Value, input.Page, input.PageSize);
    }
    /// <summary>
    /// 新增实体
    /// </summary>
    /// <param name="entity">业务实体</param>
    /// <returns>操作结果或完成任务</returns>
    public async Task InsertAsync(T entity)
    {
        var id = organization.RequiredId;
        if (!DatabaseFactory.IsCatalog(typeof(T)) && entity.OrganizationId.HasValue && entity.OrganizationId != id) throw new BusinessException("业务数据只能写入本次登录的组织库", HttpStatusCode.Forbidden);
        if (!DatabaseFactory.IsShared(typeof(T)) && (!organization.IsAdministrator || entity.OrganizationId is null)) entity.OrganizationId = id;
        await db.Insertable(entity).ExecuteCommandAsync();

    }
    /// <summary>
    /// 保存实体变更
    /// </summary>
    /// <param name="entity">业务实体</param>
    /// <returns>操作结果或完成任务</returns>
    public async Task UpdateAsync(T entity)
    {
        var organizationId = organization.RequiredId;
        if (!DatabaseFactory.IsShared(typeof(T)) && !organization.IsAdministrator && entity.OrganizationId != organizationId) throw new BusinessException("不能操作其他组织的数据", HttpStatusCode.Forbidden);
        if (!await (await QueryAsync(null)).Where(x => x.Id == entity.Id).AnyAsync()) throw new BusinessException("数据不存在或无权访问", HttpStatusCode.NotFound);
        // PostgreSQL 保留微秒 返回相同精度的版本避免下次更新误判冲突
        var expectedVersion = entity.UpdatedAt;
        entity.UpdatedAt = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);
        entity.UpdateByUserId = CurrentUser.ActorId(http.HttpContext);
        var affected = await db.Updateable(entity).Where(x => x.Id == entity.Id && !x.IsDeleted)
            .WhereIF(expectedVersion.HasValue, x => x.UpdatedAt == expectedVersion).WhereIF(!expectedVersion.HasValue, x => x.UpdatedAt == null).WhereIF(!DatabaseFactory.IsShared(typeof(T)) && !organization.IsAdministrator, x => x.OrganizationId == organizationId).ExecuteCommandAsync();
        if (affected == 0) throw new BusinessException("数据已被其他人修改，请刷新后重试", HttpStatusCode.Conflict);
    }
    /// <summary>
    /// 只更新软删除标记 修改时间和最后修改用户
    /// </summary>
    /// <param name="entity">业务实体</param>
    /// <returns>操作结果或完成任务</returns>
    public async Task SoftDeleteAsync(T entity)
    {
        var organizationId = organization.RequiredId;
        var actorId = CurrentUser.ActorId(http.HttpContext);
        if (!await (await QueryAsync(null)).Where(x => x.Id == entity.Id).AnyAsync()) throw new BusinessException("数据不存在或无权访问", HttpStatusCode.NotFound);
        // 仅更新删除标记 防止读取之后其他请求的字段变化被覆盖
        await db.Updateable<T>().SetColumns(x => new T { IsDeleted = true, UpdatedAt = DateTime.UtcNow })
            .SetColumnsIF(actorId.HasValue, x => x.UpdateByUserId == actorId.GetValueOrDefault())
            .SetColumnsIF(!actorId.HasValue, x => x.UpdateByUserId == null)
            .Where(x => x.Id == entity.Id && !x.IsDeleted).WhereIF(!DatabaseFactory.IsShared(typeof(T)) && !organization.IsAdministrator, x => x.OrganizationId == organizationId).ExecuteCommandAsync();
    }
    /// <summary>
    /// 将驱动读取的本地时间或无时区标记统一为 UTC 本项目时间列均为带时区时间戳
    /// </summary>
    /// <param name="entity">读取实体</param>
    /// <returns>规范时间后的实体</returns>
    internal static T? NormalizeUtc(T? entity)
    {
        if (entity is null) return null;
        foreach (var property in UtcProperties)
        {
            if (property.GetValue(entity) is DateTime value)
                property.SetValue(entity, UtcTime.FromDatabase(value));
        }
        return entity;
    }
    #endregion
}
/// <summary>
/// 同一请求的事务边界 业务服务决定事务范围 仓储共享连接
/// </summary>
/// <param name="connections">请求数据库连接边界</param>
/// <param name="logger">事务异常日志</param>
/// <param name="factory">主库锁连接工厂</param>
/// <param name="configuration">跨库管理锁超时配置</param>
public sealed class DatabaseUnitOfWork(DatabaseConnections connections, ILogger<DatabaseUnitOfWork> logger, DatabaseFactory factory, IConfiguration configuration)
{
    /// <summary>
    /// 按当前实体或组织上下文取得数据库连接
    /// </summary>
    private SqlSugarClient db = null!;
    /// <summary>
    /// 当前工作单元是否处于事务中
    /// </summary>
    private bool active;
    /// <summary>
    /// 嵌套业务失败后标记整个事务必须回滚
    /// </summary>
    private bool rollbackOnly;
    /// <summary>
    /// 当前事务复用的外层管理锁标识
    /// </summary>
    private string? externalManagementLockKey;
    /// <summary>
    /// 获取当前事务的跨实例锁 调用者必须位于事务中
    /// </summary>
    /// <param name="key">锁标识</param>
    /// <returns>加锁任务</returns>
    public async Task LockAsync(string key)
    {
        if (!active) throw new InvalidOperationException("事务锁必须在 ExecuteAsync 内获取");
        // 独立连接已经持有该锁 当前事务再次申请会等待自身且无法提交释放
        if (string.Equals(externalManagementLockKey, key, StringComparison.Ordinal)) return;
        await DatabaseFactory.LockTransactionAsync(db, key);
    }
    /// <summary>
    /// 在现有事务和业务键锁内保存配置 保留主键及原始创建信息
    /// </summary>
    /// <typeparam name="T">配置实体类型</typeparam>
    /// <param name="row">新配置内容</param>
    /// <param name="key">组织内唯一业务键</param>
    /// <param name="match">固定组织与业务键条件</param>
    /// <param name="columns">允许修改的业务及审计列</param>
    /// <returns>保存任务</returns>
    public async Task SaveAsync<T>(T row, string key, Expression<Func<T, bool>> match, Expression<Func<T, object>> columns) where T : BaseEntity, new()
    {
        if (!active || !ReferenceEquals(db, connections.For(typeof(T)))) throw new InvalidOperationException("配置保存必须位于所属数据库事务中");
        await LockAsync($"save:{typeof(T).Name}:{row.OrganizationId}:{key}");
        row.UpdatedAt = row.CreatedAt;
        row.UpdateByUserId = row.CreatedByUserId;
        if (await db.Updateable(row).UpdateColumns(columns).Where(match).ExecuteCommandAsync() > 0) return;
        row.UpdatedAt = null;
        row.UpdateByUserId = null;
        await db.Insertable(row).ExecuteCommandAsync();
    }
    /// <summary>
    /// 跨数据库管理操作共用主库锁 防止部门删除与账号分配并发产生无效关联
    /// </summary>
    /// <param name="key">组织管理锁</param>
    /// <returns>仅持有锁的独立连接 释放连接自动结束锁事务</returns>
    private async Task<NpgsqlConnection> AcquireManagementLockAsync(string key)
    {
        var connection = new NpgsqlConnection(factory.ConnectionString(factory.CatalogName, false));
        try
        {
            await connection.OpenAsync();
            await connection.BeginTransactionAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT set_config('lock_timeout', @timeout, true)";
            command.Parameters.AddWithValue("timeout", configuration.GetValue<int>("Database:ManagementLockTimeoutSeconds") + "s");
            await command.ExecuteNonQueryAsync();
            command.CommandText = "SELECT pg_advisory_xact_lock(hashtext(@key))";
            command.Parameters.Clear();
            command.Parameters.AddWithValue("key", key);
            await command.ExecuteNonQueryAsync();
            return connection;
        }
        catch { await connection.DisposeAsync(); throw; }
    }
    /// <summary>
    /// 顺序嵌套调用共享事务 仅最外层提交 内层失败标记整批回滚
    /// </summary>
    /// <typeparam name="T">结果类型</typeparam>
    /// <param name="action">事务业务 不在同一作用域并行使用数据库客户端</param>
    /// <param name="lockKey">跨实例锁标识</param>
    /// <param name="catalog">是否使用主库事务</param>
    /// <returns>业务结果</returns>
    public async Task<T> ExecuteAsync<T>(Func<Task<T>> action, string? lockKey = null, bool catalog = false)
    {
        var requested = catalog ? connections.Catalog : connections.Tenant;
        if (active)
        {
            if (!ReferenceEquals(db, requested)) throw new InvalidOperationException("不能将主库和组织库写入伪装成同一事务");
            try
            {
                if (lockKey is not null) await LockAsync(lockKey);
                return await action();
            }
            catch { rollbackOnly = true; throw; }
        }

        // 用户在主库 部门角色在组织库 用主库独立事务只持有锁 不混合两库写入事务
        await using var managementLock = lockKey?.StartsWith("management:", StringComparison.Ordinal) == true
            ? await AcquireManagementLockAsync(lockKey) : null;
        db = requested;
        await db.Ado.BeginTranAsync();
        active = true;
        rollbackOnly = false;
        externalManagementLockKey = managementLock is null ? null : lockKey;
        try
        {
            // 同时约束事务内的行锁和咨询锁 避免请求无限等待
            await db.Ado.GetScalarAsync("SELECT set_config('lock_timeout', @timeout, true)",
                new { timeout = configuration.GetValue<int>("Database:ManagementLockTimeoutSeconds") + "s" });
            if (lockKey is not null) await LockAsync(lockKey);
            var result = await action();
            if (rollbackOnly) throw new BusinessException("事务中的部分操作失败 本次修改已全部撤销", HttpStatusCode.Conflict);
            await db.Ado.CommitTranAsync();
            return result;
        }
        catch
        {
            try { await db.Ado.RollbackTranAsync(); }
            catch (Exception rollbackError) { logger.LogError(rollbackError, "事务回滚失败"); }
            throw;
        }
        finally { active = false; rollbackOnly = false; externalManagementLockKey = null; }
    }
}
#endregion
