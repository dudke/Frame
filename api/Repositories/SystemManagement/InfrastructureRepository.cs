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
    /// 按内置类型查询字典项
    /// </summary>
    /// <param name="type">内置字典类型</param>
    /// <param name="includeDisabled">是否包含停用项</param>
    /// <returns>字典条目</returns>
    public Task<List<DictionaryItem>> DictionaryAsync(BuiltInDictionaryType type, bool includeDisabled)
        => DictionaryAsync(type.Code(), includeDisabled);
    /// <summary>
    /// 按内置类型查询字典类型定义
    /// </summary>
    /// <param name="type">内置字典类型</param>
    /// <returns>类型定义</returns>
    public Task<DictionaryType?> DictionaryDefinitionAsync(BuiltInDictionaryType type)
        => DictionaryDefinitionAsync(type.Code());
    /// <summary>
    /// 读取当前组织有效配置 限制最大返回条数
    /// </summary>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public Task<List<SystemConfig>> ConfigsAsync() => connections.Tenant.Queryable<SystemConfig>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && !x.Code.StartsWith("runtime:")).OrderBy(x => x.Code).Take(1000).ToListAsync();

    /// <summary>
    /// 按组织和编码读取有效配置
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public Task<SystemConfig?> ConfigAsync(string code) => connections.Tenant.Queryable<SystemConfig>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Code == code).FirstAsync()!;

    /// <summary>在当前组织软删除配置并记录修改人。</summary>
    public Task DeleteConfigAsync(string code, long actor) => connections.Tenant.Updateable<SystemConfig>()
        .SetColumns(x => new SystemConfig { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
        .Where(x => x.Code == code && x.OrganizationId == organization.RequiredId && !x.IsDeleted).ExecuteCommandAsync();

    /// <summary>列出当前组织仍有有效条目的字典类型，包含停用条目。</summary>
    public Task<List<string>> DictionaryTypesAsync() => connections.Tenant.Queryable<DictionaryItem>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId)
        .GroupBy(x => x.Type).OrderBy(x => x.Type).Select(x => x.Type).ToListAsync();

    /// <summary>读取组织字典类型，包括尚无条目的类型。</summary>
    public Task<List<DictionaryType>> DictionaryDefinitionsAsync() => connections.Tenant.Queryable<DictionaryType>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).OrderBy(x => x.Code).ToListAsync();

    /// <summary>读取组织内单个类型。</summary>
    public Task<DictionaryType?> DictionaryDefinitionAsync(string code) => connections.Tenant.Queryable<DictionaryType>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Code == code).FirstAsync()!;

    /// <summary>保存类型元数据。</summary>
    public Task SaveDictionaryDefinitionAsync(DictionaryType row) => connections.Tenant.Ado.ExecuteCommandAsync("""
        INSERT INTO sys_dictionary_type (id,created_at,created_by_user_id,is_deleted,organization_id,code,name,remark,enabled)
        VALUES (@Id,@CreatedAt,@CreatedByUserId,false,@OrganizationId,@Code,@Name,@Remark,@Enabled)
        ON CONFLICT (code) DO UPDATE SET name=EXCLUDED.name,remark=EXCLUDED.remark,enabled=EXCLUDED.enabled,
          is_deleted=false,updated_at=EXCLUDED.created_at,update_by_user_id=EXCLUDED.created_by_user_id
        """, new { row.Id, row.CreatedAt, row.CreatedByUserId, row.OrganizationId, row.Code, row.Name, row.Remark, row.Enabled });

    /// <summary>类型有有效条目时拒绝删除。</summary>
    public Task<int> DeleteDictionaryDefinitionAsync(string code, long actor) => connections.Tenant.Ado.ExecuteCommandAsync("""
        UPDATE sys_dictionary_type SET is_deleted=true,updated_at=@now,update_by_user_id=@actor
        WHERE code=@code AND organization_id=@organizationId AND is_deleted=false
          AND NOT EXISTS(SELECT 1 FROM sys_dictionary WHERE type=@code AND organization_id=@organizationId AND is_deleted=false)
        """, new { code, actor, now = DateTime.UtcNow, organizationId = organization.RequiredId });

    /// <summary>
    /// 按唯一编码原子新增或更新 仅更新业务列并保留创建信息
    /// </summary>
    /// <param name="row">待保存的实体记录</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SaveConfigAsync(SystemConfig row)
    {
        // 冲突时只更新业务列 保留原始创建者 雪花主键与创建时间
        await connections.Tenant.Ado.ExecuteCommandAsync("""
            INSERT INTO sys_config (id, created_at, created_by_user_id, is_deleted, organization_id, code, name, value, remark)
            VALUES (@Id, @CreatedAt, @CreatedByUserId, false, @OrganizationId, @Code, @Name, @Value, @Remark)
            ON CONFLICT (code) DO UPDATE SET name=EXCLUDED.name, value=EXCLUDED.value, remark=EXCLUDED.remark,
              is_deleted=false, updated_at=EXCLUDED.created_at, update_by_user_id=EXCLUDED.created_by_user_id
            """, new { row.Id, row.CreatedAt, row.CreatedByUserId, row.OrganizationId, row.Code, row.Name, row.Value, row.Remark });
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
        INSERT INTO sys_dictionary (id, created_at, created_by_user_id, is_deleted, organization_id, type, code, name, sort, enabled, remark)
        VALUES (@Id, @CreatedAt, @CreatedByUserId, false, @OrganizationId, @Type, @Code, @Name, @Sort, @Enabled, @Remark)
        ON CONFLICT (type, code) DO UPDATE SET name=EXCLUDED.name, sort=EXCLUDED.sort, enabled=EXCLUDED.enabled, remark=EXCLUDED.remark,
          is_deleted=false, updated_at=EXCLUDED.created_at, update_by_user_id=EXCLUDED.created_by_user_id
        """, new { row.Id, row.CreatedAt, row.CreatedByUserId, row.OrganizationId, row.Type, row.Code, row.Name, row.Sort, row.Enabled, row.Remark });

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
    /// 统计当前组织当前接收用户的全部未读通知
    /// </summary>
    /// <param name="user">接收用户标识</param>
    /// <returns>异步操作完成任务</returns>
    public Task<int> UnreadNotificationsAsync(long user) => connections.Tenant.Queryable<UserNotification>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.UserId == user && x.ReadAt == null).CountAsync();

    /// <summary>仅标记当前组织当前接收用户的通知为已读，重复调用不改变阅读时间。</summary>
    public Task MarkReadAsync(long id, long user) => connections.Tenant.Updateable<UserNotification>()
        .SetColumns(x => new UserNotification { ReadAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow, UpdateByUserId = user })
        .Where(x => x.Id == id && x.UserId == user && x.OrganizationId == organization.RequiredId && !x.IsDeleted && x.ReadAt == null).ExecuteCommandAsync();

    /// <summary>将当前用户当前组织的全部未读通知标记已读，包括尚未加载的分页。</summary>
    public Task MarkAllReadAsync(long user) => connections.Tenant.Updateable<UserNotification>()
        .SetColumns(x => new UserNotification { ReadAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow, UpdateByUserId = user })
        .Where(x => x.UserId == user && x.OrganizationId == organization.RequiredId && !x.IsDeleted && x.ReadAt == null).ExecuteCommandAsync();
    /// <summary>
    /// 插入当前组织业务审计记录
    /// </summary>
    /// <param name="row">待保存的实体记录</param>
    /// <returns>异步操作完成任务</returns>
    public Task InsertAuditAsync(BusinessAuditLog row) => connections.Tenant.Insertable(row).ExecuteCommandAsync();
}
