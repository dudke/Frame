using API.Entities;
using API.Infrastructure;
using API.Services;
using SqlSugar;

namespace API.Repositories;

/// <summary>
/// 组织基础设施持久化 所有查询固定当前已验证组织
/// </summary>
/// <param name="connections">当前作用域数据库连接</param>
/// <param name="organization">已验证的当前组织上下文</param>
public sealed class InfrastructureRepository(DatabaseConnections connections, OrganizationContext organization)
{
    /// <summary>
    /// 读取当前组织有效配置 限制最大返回条数
    /// </summary>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public Task<List<SystemConfig>> ConfigsAsync() => connections.Tenant.Queryable<SystemConfig>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).OrderBy(x => x.Code).Take(1000).ToListAsync();

    /// <summary>
    /// 按组织和编码读取有效配置
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public Task<SystemConfig?> ConfigAsync(string code) => connections.Tenant.Queryable<SystemConfig>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Code == code).FirstAsync()!;

    /// <summary>
    /// 按唯一编码原子新增或更新 仅更新业务列并保留创建信息
    /// </summary>
    /// <param name="row">待保存的实体记录</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SaveConfigAsync(SystemConfig row)
    {
        // 冲突时只更新业务列 保留原始创建者 雪花主键与创建时间
        await connections.Tenant.Ado.ExecuteCommandAsync("""
            INSERT INTO sys_config (id, created_at, created_by_user_id, is_deleted, organization_id, code, name, value)
            VALUES (@Id, @CreatedAt, @CreatedByUserId, false, @OrganizationId, @Code, @Name, @Value)
            ON CONFLICT (code) DO UPDATE SET name=EXCLUDED.name, value=EXCLUDED.value,
              is_deleted=false, updated_at=EXCLUDED.created_at, update_by_user_id=EXCLUDED.created_by_user_id
            """, row);
    }

    /// <summary>
    /// 查询组织字典类型 按排序值及编码稳定排序
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="includeDisabled">是否包含停用条目</param>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public Task<List<DictionaryItem>> DictionaryAsync(string type, bool includeDisabled) => connections.Tenant.Queryable<DictionaryItem>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Type == type)
        .WhereIF(!includeDisabled, x => x.Enabled).OrderBy(x => x.Sort).OrderBy(x => x.Code).Take(1000).ToListAsync();

    /// <summary>
    /// 按字典类型与编码原子保存并恢复软删除条目
    /// </summary>
    /// <param name="row">待保存的实体记录</param>
    /// <returns>异步操作完成任务</returns>
    public Task SaveDictionaryAsync(DictionaryItem row) => connections.Tenant.Ado.ExecuteCommandAsync("""
        INSERT INTO sys_dictionary (id, created_at, created_by_user_id, is_deleted, organization_id, type, code, name, sort, enabled)
        VALUES (@Id, @CreatedAt, @CreatedByUserId, false, @OrganizationId, @Type, @Code, @Name, @Sort, @Enabled)
        ON CONFLICT (type, code) DO UPDATE SET name=EXCLUDED.name, sort=EXCLUDED.sort, enabled=EXCLUDED.enabled,
          is_deleted=false, updated_at=EXCLUDED.created_at, update_by_user_id=EXCLUDED.created_by_user_id
        """, row);

    /// <summary>
    /// 在当前组织范围软删除字典项并维护修改人
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="code">组织内业务编码</param>
    /// <param name="actor">操作用户标识</param>
    /// <returns>异步操作完成任务</returns>
    public Task DeleteDictionaryAsync(string type, string code, long actor) => connections.Tenant.Updateable<DictionaryItem>()
        .SetColumns(x => new DictionaryItem { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
        .Where(x => x.Type == type && x.Code == code && x.OrganizationId == organization.RequiredId && !x.IsDeleted).ExecuteCommandAsync();

    /// <summary>
    /// 使用 PostgreSQL 冲突更新原子递增序列 避免并发产生重复值
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <param name="actor">操作用户标识</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<long> NextAsync(string code, long actor)
    {
        var row = new SequenceCounter { Code = code, OrganizationId = organization.RequiredId, CreatedByUserId = actor };
        var value = await connections.Tenant.Ado.GetScalarAsync("""
            INSERT INTO sys_sequence (id, created_at, created_by_user_id, is_deleted, organization_id, code, value)
            VALUES (@Id, @CreatedAt, @CreatedByUserId, false, @OrganizationId, @Code, 1)
            ON CONFLICT (code) DO UPDATE SET value=sys_sequence.value+1, updated_at=EXCLUDED.created_at,
              update_by_user_id=EXCLUDED.created_by_user_id
            RETURNING value
            """, row);
        return Convert.ToInt64(value);
    }

    /// <summary>
    /// 插入通知记录
    /// </summary>
    /// <param name="row">待保存的实体记录</param>
    /// <returns>异步操作完成任务</returns>
    public Task InsertNotificationAsync(UserNotification row) => connections.Tenant.Insertable(row).ExecuteCommandAsync();
    /// <summary>
    /// 按接收用户和组织读取通知游标分页
    /// </summary>
    /// <param name="user">接收用户标识</param>
    /// <param name="before">分页游标 查询该主键之前的通知</param>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public async Task<List<UserNotification>> NotificationsAsync(long user, long? before)
    {
        var cursor = before.GetValueOrDefault();
        var rows = await connections.Tenant.Queryable<UserNotification>()
            .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.UserId == user)
            .WhereIF(before.HasValue, x => x.Id < cursor).OrderBy(x => x.Id, OrderByType.Desc).Take(100).ToListAsync();
        foreach (var row in rows) BaseRepository<UserNotification>.NormalizeUtc(row);
        return rows;
    }
    /// <summary>
    /// 仅标记当前组织当前接收用户的通知为已读
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <param name="user">接收用户标识</param>
    /// <returns>异步操作完成任务</returns>
    public Task MarkReadAsync(long id, long user) => connections.Tenant.Updateable<UserNotification>()
        .SetColumns(x => new UserNotification { ReadAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow, UpdateByUserId = user })
        .Where(x => x.Id == id && x.UserId == user && x.OrganizationId == organization.RequiredId && !x.IsDeleted && x.ReadAt == null).ExecuteCommandAsync();
    /// <summary>
    /// 插入当前组织业务审计记录
    /// </summary>
    /// <param name="row">待保存的实体记录</param>
    /// <returns>异步操作完成任务</returns>
    public Task InsertAuditAsync(BusinessAuditLog row) => connections.Tenant.Insertable(row).ExecuteCommandAsync();
}
