// 页面路由 /configuration/system-config
// 页面路由 /configuration/dictionary
using API.Common.Repositories;
using API.Common.Services;
using API.Domains.Configuration.Entities;
using API.Domains.Logs.Entities;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using SqlSugar;
using API.Tools.Common;

namespace API.Domains.Configuration.Repositories;

/// <summary>
/// 组织基础设施持久化 所有查询固定当前已验证组织
/// </summary>
/// <param name="connections">当前作用域数据库连接</param>
/// <param name="organization">已验证的当前组织上下文</param>
/// <param name="unit">配置写入事务</param>
public sealed partial class InfrastructureRepository(DatabaseConnections connections, OrganizationContext organization, DatabaseUnitOfWork unit)
{
    /// <summary>字典写入与审计同事务提交，以最新审计标识隔离旧缓存和并发回填。</summary>
    public Task<long> DictionaryVersionAsync(bool platform)
    {
        var owner = platform ? 0 : organization.RequiredId;
        return (platform ? connections.Catalog : connections.Tenant).Queryable<BusinessAuditLog>()
            .Where(x => x.Module == "dictionary" && x.OrganizationId == owner)
            .OrderByDescending(x => x.Id).Select(x => x.Id).FirstAsync();
    }

    /// <summary>
    /// 一次投影界面所需的三个非敏感配置
    /// </summary>
    /// <returns>编码与配置值</returns>
    public async Task<Dictionary<string, string>> AppearanceAsync() => organization.Id == null ? [] : (await connections.Tenant.Queryable<SystemConfig>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId
            && new[] { "ui:system-name", "ui:welcome-message", "notifications:popup-enabled" }.Contains(x.Code))
        .Select(x => new { x.Code, x.Value }).ToListAsync()).ToDictionary(x => x.Code, x => x.Value);
    /// <summary>
    /// 业务字典在数据库中验证启用类型并投影分页选项
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="input">搜索及分页</param>
    /// <returns>有限选项</returns>
    public async Task<DorpOption[]> DictionaryOptionsAsync(string type, DorpQuery input)
    {
        new PageQuery { Page = input.Page, PageSize = input.PageSize }.EnsureValid();
        if (input.PageSize > 200 || (input.Keyword?.Length ?? 0) > 100 || (input.Code?.Length ?? 0) > 100) throw new BusinessException("下拉查询内容过长或无效");
        if (IsPlatformDictionary(type))
        {
            if(!await connections.Catalog.Queryable<DictionaryType>().Where(x=>x.OrganizationId==0&&x.Code==type&&!x.IsDeleted&&x.Enabled).AnyAsync())return [];
            var rows = await PlatformItemsAsync(type, false); var term = input.Keyword ?? "";
            return rows.Where(x => (input.Ids.Length == 0 || input.Ids.Contains(x.Id)) && (string.IsNullOrEmpty(input.Code) || x.Code == input.Code) && (term.Length == 0 || x.Name.Contains(term, StringComparison.OrdinalIgnoreCase) || x.Code.Contains(term, StringComparison.OrdinalIgnoreCase))).Skip((input.Page-1)*input.PageSize).Take(input.PageSize).Select(x=>new DorpOption(x.Id,x.Code,x.Name)).ToArray();
        }
        var keyword = input.Keyword?.Trim() ?? "";
        return (await connections.Tenant.Queryable<DictionaryItem>().Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == organization.RequiredId && x.Type == type
            && SqlFunc.Subqueryable<DictionaryType>().Where(t => !t.IsDeleted && t.Enabled && t.OrganizationId == organization.RequiredId && t.Code == x.Type).Any())
            .WhereIF(keyword.Length > 0, x => x.Code.Contains(keyword) || x.Name.Contains(keyword))
            .WhereIF(input.Ids.Length > 0, x => input.Ids.Contains(x.Id))
            .WhereIF(!string.IsNullOrEmpty(input.Code), x => x.Code == input.Code)
            .OrderBy(x => x.Sort).OrderBy(x => x.Code).Select(x => new DorpOption { Id = x.Id, Code = x.Code, Name = x.Name })
            .ToPageListAsync(input.Page, input.PageSize)).ToArray();
    }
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

    /// <summary>
    /// 在当前组织软删除配置并记录修改人
    /// </summary>
    /// <param name="code">连接配置编码</param>
    /// <param name="actor">当前操作账号</param>
    public Task DeleteConfigAsync(string code, long actor) => connections.Tenant.Updateable<SystemConfig>()
        .SetColumns(x => new SystemConfig { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
        .Where(x => x.Code == code && x.OrganizationId == organization.RequiredId && !x.IsDeleted).ExecuteCommandAsync();

    /// <summary>
    /// 列出当前组织仍有有效条目的字典类型 包含停用条目
    /// </summary>
    public Task<List<string>> DictionaryTypesAsync() => connections.Tenant.Queryable<DictionaryItem>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId)
        .GroupBy(x => x.Type).OrderBy(x => x.Type).Select(x => x.Type).ToListAsync();

    /// <summary>
    /// 读取组织字典类型 包括尚无条目的类型
    /// </summary>
    public Task<List<DictionaryType>> DictionaryDefinitionsAsync() => connections.Tenant.Queryable<DictionaryType>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).OrderBy(x => x.Code).ToListAsync();

    /// <summary>
    /// 读取组织内单个类型
    /// </summary>
    /// <param name="code">连接配置编码</param>
    public Task<DictionaryType?> DictionaryDefinitionAsync(string code) => connections.Tenant.Queryable<DictionaryType>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Code == code).FirstAsync()!;

    /// <summary>
    /// 保存类型元数据
    /// </summary>
    public Task SaveDictionaryDefinitionAsync(DictionaryType row) => unit.SaveAsync(row, row.Code,
        x => x.OrganizationId == organization.RequiredId && x.Code == row.Code,
        x => new { x.Name, x.Remark, x.Category, x.Enabled, x.IsDeleted, x.UpdatedAt, x.UpdateByUserId });

    /// <summary>
    /// 类型有有效条目时拒绝删除
    /// </summary>
    /// <param name="code">连接配置编码</param>
    /// <param name="actor">当前操作账号</param>
    public Task<int> DeleteDictionaryDefinitionAsync(string code, long actor) => connections.Tenant.Updateable<DictionaryType>()
        .SetColumns(x => new DictionaryType { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
        .Where(x => x.Code == code && x.OrganizationId == organization.RequiredId && !x.IsDeleted && !x.IsSystem
            && !SqlFunc.Subqueryable<DictionaryItem>().Where(item => item.Type == code
                && item.OrganizationId == organization.RequiredId && !item.IsDeleted).Any()).ExecuteCommandAsync();

    /// <summary>
    /// 按唯一编码原子新增或更新 仅更新业务列并保留创建信息
    /// </summary>
    /// <param name="row">待保存的实体记录</param>
    /// <returns>异步操作完成任务</returns>
    public Task SaveConfigAsync(SystemConfig row) => unit.SaveAsync(row, row.Code,
        x => x.OrganizationId == organization.RequiredId && x.Code == row.Code,
        x => new { x.Name, x.Value, x.Remark, x.IsDeleted, x.UpdatedAt, x.UpdateByUserId });

    /// <summary>
    /// 查询组织字典类型 按排序值及编码稳定排序
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="includeDisabled">是否包含停用条目</param>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public Task<List<DictionaryItem>> DictionaryAsync(string type, bool includeDisabled) => IsPlatformDictionary(type) ? PlatformItemsAsync(type, includeDisabled) : connections.Tenant.Queryable<DictionaryItem>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Type == type)
        .WhereIF(!includeDisabled, x => x.Enabled).OrderBy(x => x.Sort).OrderBy(x => x.Code).Take(1000).ToListAsync();

    /// <summary>
    /// 按字典类型与编码原子保存并恢复软删除条目
    /// </summary>
    /// <param name="row">待保存的实体记录</param>
    /// <returns>异步操作完成任务</returns>
    public Task SaveDictionaryAsync(DictionaryItem row) => unit.SaveAsync(row, row.Type + ":" + row.Code,
        x => x.OrganizationId == organization.RequiredId && x.Type == row.Type && x.Code == row.Code,
        x => new { x.Name, x.Sort, x.Enabled, x.Remark, x.IsDeleted, x.UpdatedAt, x.UpdateByUserId });

    /// <summary>
    /// 在当前组织范围软删除字典项并维护修改人
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="code">组织内业务编码</param>
    /// <param name="actor">操作用户标识</param>
    /// <returns>异步操作完成任务</returns>
    public Task DeleteDictionaryAsync(string type, string code, long actor) => connections.Tenant.Updateable<DictionaryItem>()
        .SetColumns(x => new DictionaryItem { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
        .Where(x => x.Type == type && x.Code == code && x.OrganizationId == organization.RequiredId && !x.IsDeleted && !x.IsSystem).ExecuteCommandAsync();

    /// <summary>
    /// 在调用方的序列事务锁内递增 避免并发产生重复值
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <param name="actor">操作用户标识</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<long> NextAsync(string code, long actor)
    {
        var row = await connections.Tenant.Queryable<SequenceCounter>()
            .Where(x => x.OrganizationId == organization.RequiredId && x.Code == code).FirstAsync();
        if (row is null)
        {
            row = new SequenceCounter { Code = code, OrganizationId = organization.RequiredId, CreatedByUserId = actor, Value = 1 };
            await connections.Tenant.Insertable(row).ExecuteCommandAsync();
        }
        else
        {
            row.Value = checked(row.Value + 1);
            row.UpdatedAt = DateTime.UtcNow;
            row.UpdateByUserId = actor;
            await connections.Tenant.Updateable(row).UpdateColumns(x => new { x.Value, x.UpdatedAt, x.UpdateByUserId }).ExecuteCommandAsync();
        }
        return row.Value;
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
            .WhereIF(before.HasValue, x => x.Id < cursor).OrderBy(x => x.Id, OrderByType.Desc).Take(100)
            .Select(x => new UserNotification { Id = x.Id, Title = x.Title, Content = x.Content, Category = x.Category,
                CategoryName = x.CategoryName, CreatedAt = x.CreatedAt, ReadAt = x.ReadAt }).ToListAsync();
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

    /// <summary>
    /// 仅标记当前组织当前接收用户的通知为已读 重复调用不改变阅读时间
    /// </summary>
    public Task MarkReadAsync(long id, long user) => connections.Tenant.Updateable<UserNotification>()
        .SetColumns(x => new UserNotification { ReadAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow, UpdateByUserId = user })
        .Where(x => x.Id == id && x.UserId == user && x.OrganizationId == organization.RequiredId && !x.IsDeleted && x.ReadAt == null).ExecuteCommandAsync();

    /// <summary>
    /// 将当前用户当前组织的全部未读通知标记已读 包括尚未加载的分页
    /// </summary>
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
