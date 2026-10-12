using API.Entities;
using API.Infrastructure;
using API.Services;
using API.Tools.Common;
using SqlSugar;
using System.Linq.Expressions;
namespace API.Repositories;

/// <summary>
/// 集成维护表只访问已验证组织库 不允许客户端改变组织字段
/// </summary>
/// <param name="connections">当前作用域数据库连接</param>
/// <param name="organization">已验证的当前组织上下文</param>
/// <param name="options">配置或查询限制</param>
/// <param name="unit">当前组织数据库事务边界</param>
public sealed class IntegrationAdminRepository(DatabaseConnections connections, OrganizationContext organization, FrameworkOptions options, DatabaseUnitOfWork unit)
{
    private SqlSugarClient Db => connections.Tenant;
    /// <summary>
    /// 按当前组织与固定业务条件计数 排除软删除记录
    /// </summary>
    /// <param name="predicate">predicate 由调用方提供</param>
    /// <typeparam name="T">业务实体或消息数据类型</typeparam>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public Task<int> CountAsync<T>(Expression<Func<T, bool>> predicate) where T : BaseEntity, new() => Db.Queryable<T>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).Where(predicate).CountAsync();
    /// <summary>
    /// 按主键读取当前组织记录 禁止跨组织访问
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <typeparam name="T">业务实体或消息数据类型</typeparam>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<T?> GetAsync<T>(long id) where T : BaseEntity, new() => BaseRepository<T>.NormalizeUtc(await Db.Queryable<T>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Id == id).FirstAsync());
    /// <summary>
    /// 读取当前组织首条有效配置
    /// </summary>
    /// <typeparam name="T">业务实体或消息数据类型</typeparam>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<T?> FirstAsync<T>() where T : BaseEntity, new() => BaseRepository<T>.NormalizeUtc(await Db.Queryable<T>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).FirstAsync());
    /// <summary>
    /// 维护组织和审计字段 按主键判断新增或更新
    /// </summary>
    /// <param name="row">待保存的实体记录</param>
    /// <param name="actor">操作用户标识</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SaveAsync<T>(T row, long? actor) where T : BaseEntity, new()
    {
        row.OrganizationId = organization.RequiredId;
        row.UpdatedAt = DateTime.UtcNow;
        row.UpdateByUserId = actor;
        // 读写复用公共 UTC 规范化 避免序列化时间遗漏时区
        BaseRepository<T>.NormalizeUtc(row);
        if (await GetAsync<T>(row.Id) is not null) await Db.Updateable(row).ExecuteCommandAsync();
        else { row.CreatedByUserId = actor; await Db.Insertable(row).ExecuteCommandAsync(); }
    }
    /// <summary>
    /// 组合组织范围 固定业务条件及公共字段筛选后分页
    /// </summary>
    /// <param name="page">页码 从一开始</param>
    /// <param name="pageSize">每页记录数</param>
    /// <param name="predicate">predicate 由调用方提供</param>
    /// <param name="filters">统一字段查询条件 JSON</param>
    /// <typeparam name="T">业务实体或消息数据类型</typeparam>
    /// <returns>当前页记录 总数及分页信息</returns>
    public async Task<PageResponse<T>> PageAsync<T>(int page, int pageSize, Expression<Func<T, bool>> predicate, string? filters = null) where T : BaseEntity, new()
    {
        if (page < 1 || pageSize < 1 || (long)page * pageSize > int.MaxValue) throw new BusinessException("分页参数无效");
        pageSize = Math.Min(pageSize, 100);
        RefAsync<int> total = 0;
        // 公共字段查询负责校验字段和运算符 组织范围及业务固定条件始终保留
        var query = Db.Queryable<T>().Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId)
            .Where(predicate);
        var fieldPredicate = FieldCatalog.Predicate<T>(filters, options);
        if (fieldPredicate is not null) query = query.Where(fieldPredicate);
        var rows = await query.OrderBy(x => x.CreatedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc).ToPageListAsync(page, pageSize, total);
        foreach (var row in rows) BaseRepository<T>.NormalizeUtc(row);
        return new PageResponse<T>(rows, total.Value, page, pageSize);
    }
    /// <summary>
    /// 在同一事务保存邮件最终状态与本次发送记录
    /// </summary>
    /// <param name="message">邮件最终状态</param>
    /// <param name="delivery">本次发送结果</param>
    /// <param name="actor">操作用户标识</param>
    /// <returns>异步保存完成任务</returns>
    public Task SaveDeliveryAsync(MailMessageRecord message, MailDeliveryLog delivery, long? actor)
        => unit.ExecuteAsync(async () =>
        {
            await SaveAsync(message, actor);
            await SaveAsync(delivery, actor);
            return true;
        });
    /// <summary>
    /// 读取当前组织有效任务定义
    /// </summary>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public Task<List<ManagedScheduledJob>> JobsAsync() => Db.Queryable<ManagedScheduledJob>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).ToListAsync();
    /// <summary>
    /// 通过状态条件原子更新可编辑草稿 避免与发送操作竞争
    /// </summary>
    /// <param name="row">待保存的实体记录</param>
    /// <param name="actor">操作用户标识</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<bool> UpdateDraftAsync(MailMessageRecord row, long? actor) => await Db.Updateable<MailMessageRecord>()
        .SetColumns(x => new MailMessageRecord { To = row.To, Subject = row.Subject, Body = row.Body, Html = row.Html, AttachmentsJson = row.AttachmentsJson,
            Status = "Draft", Error = "", IsDeleted = row.IsDeleted, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
        .Where(x => x.Id == row.Id && x.OrganizationId == organization.RequiredId && !x.IsDeleted && (x.Status == "Draft" || x.Status == "Failed")).ExecuteCommandAsync() == 1;
    /// <summary>
    /// 将草稿或失败邮件原子切换为发送中 防止重复提交
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<bool> ClaimMailAsync(long id) => await Db.Updateable<MailMessageRecord>()
        .SetColumns(x => new MailMessageRecord { Status = "Sending", UpdatedAt = DateTime.UtcNow })
        .Where(x => x.Id == id && x.OrganizationId == organization.RequiredId && !x.IsDeleted && (x.Status == "Draft" || x.Status == "Failed")).ExecuteCommandAsync() == 1;
}
