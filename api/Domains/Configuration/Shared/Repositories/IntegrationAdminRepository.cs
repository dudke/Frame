// 页面路由 /configuration/mail
// 页面路由 /configuration/redis
// 页面路由 /configuration/scheduled-jobs
// 页面路由 /logs/job-logs
using API.Common.Entities;
using API.Common.Repositories;
using API.Common.Services;
using API.Domains.Configuration.Entities;
using API.Domains.Logs.Entities;
using API.Domains.Platform.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;
using System.Linq.Expressions;
namespace API.Domains.Configuration.Repositories;

/// <summary>
/// 集成维护表只访问已验证组织库 不允许客户端改变组织字段
/// </summary>
/// <param name="connections">当前作用域数据库连接</param>
/// <param name="organization">已验证的当前组织上下文</param>
/// <param name="options">配置或查询限制</param>
/// <param name="unit">当前组织数据库事务边界</param>
public sealed class IntegrationAdminRepository(DatabaseConnections connections, OrganizationContext organization, FrameworkOptions options, DatabaseUnitOfWork unit)
{
    /// <summary>
    /// 按当前实体或组织上下文取得数据库连接
    /// </summary>
    private SqlSugarClient Db => connections.Tenant;
    /// <summary>
    /// 读取组织消息队列连接列表
    /// </summary>
    /// <returns>连接列表</returns>
    public Task<List<RabbitMqConnection>> RabbitAccountsAsync() => ReadUtcAsync(Db.Queryable<RabbitMqConnection>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).OrderBy(x => x.CreatedAt).ToListAsync());
    /// <summary>
    /// 使用组织锁原子切换默认消息队列连接
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <returns>选择完成任务</returns>
    public Task<bool> SelectRabbitAsync(string code) => unit.ExecuteAsync(async () =>
    {
        await unit.LockAsync("rabbitmq-config:" + organization.RequiredId);
        await Db.Updateable<RabbitMqConnection>().SetColumns(x => x.IsDefault == false)
            .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).ExecuteCommandAsync();
        if (await Db.Updateable<RabbitMqConnection>().SetColumns(x => x.IsDefault == true)
            .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Code == code && x.Enabled && x.VerifiedAt != null).ExecuteCommandAsync() != 1)
            throw new BusinessException("请先测试RabbitMQ连接", HttpStatusCode.Conflict);
        return true;
    });
    /// <summary>
    /// 读取组织内全部有效 Redis 配置
    /// </summary>
    /// <returns>连接配置集合</returns>
    public Task<List<RedisConnectionSetting>> RedisAccountsAsync() => ReadUtcAsync(Db.Queryable<RedisConnectionSetting>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).OrderBy(x => x.CreatedAt).ToListAsync());
    /// <summary>
    /// 返回组织缓存使用的选中配置
    /// </summary>
    /// <returns>选中配置或空</returns>
    public async Task<RedisConnectionSetting?> DefaultRedisAsync() => BaseRepository<RedisConnectionSetting>.NormalizeUtc(await Db.Queryable<RedisConnectionSetting>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.IsDefault).FirstAsync());

    /// <summary>
    /// 单次往返汇总工作台服务指标 不读取配置密码和完整连接列表
    /// </summary>
    /// <param name="today">UTC 当日起点</param>
    /// <param name="mail">是否可见邮件指标</param>
    /// <param name="jobs">是否可见任务指标</param>
    /// <returns>当前组织的服务统计</returns>
    public Task<IntegrationOverviewCounts> OverviewCountsAsync(DateTime today, bool mail, bool jobs)
    {
        if (!mail && !jobs) return Task.FromResult(new IntegrationOverviewCounts());
        var org = organization.RequiredId;
        // 外层聚合即使没有发送记录也返回一行 其他指标由标量子查询合并
        return Db.Queryable<MailDeliveryLog>().Where(x => mail && !x.IsDeleted && x.OrganizationId == org && x.CreatedAt >= today)
            .Select(x => new IntegrationOverviewCounts
            {
                MailConfigured = SqlFunc.Subqueryable<MailAccount>().Where(a => mail && !a.IsDeleted && a.OrganizationId == org && a.IsDefault).Any(),
                MailEnabled = SqlFunc.Subqueryable<MailAccount>().Where(a => mail && !a.IsDeleted && a.OrganizationId == org && a.IsDefault && a.Enabled).Any(),
                MailSent = SqlFunc.IsNull(SqlFunc.AggregateSum(SqlFunc.IIF(x.IsSuccess, 1, 0)), 0),
                MailFailed = SqlFunc.IsNull(SqlFunc.AggregateSum(SqlFunc.IIF(x.IsSuccess, 0, 1)), 0),
                MailDrafts = SqlFunc.Subqueryable<MailMessageRecord>().Where(m => mail && !m.IsDeleted && m.OrganizationId == org && (m.Status == "Draft" || m.Status == "Failed")).Count(),
                JobTotal = SqlFunc.Subqueryable<ManagedScheduledJob>().Where(j => jobs && !j.IsDeleted && j.OrganizationId == org).Count(),
                JobActive = SqlFunc.Subqueryable<ManagedScheduledJob>().Where(j => jobs && !j.IsDeleted && j.OrganizationId == org && j.Enabled).Count(),
                JobRunning = SqlFunc.Subqueryable<ScheduledJobRun>().Where(r => jobs && !r.IsDeleted && r.OrganizationId == org && r.Status == "Running").Count(),
                JobSuccess = SqlFunc.Subqueryable<ScheduledJobRun>().Where(r => jobs && !r.IsDeleted && r.OrganizationId == org && r.Status == "Success" && r.CreatedAt >= today).Count(),
                JobFailed = SqlFunc.Subqueryable<ScheduledJobRun>().Where(r => jobs && !r.IsDeleted && r.OrganizationId == org && r.Status == "Failed" && r.CreatedAt >= today).Count()
            }).SingleAsync();
    }
    /// <summary>
    /// 在调用方事务内持久化选中的连接配置
    /// </summary>
    /// <param name="code">连接编码</param>
    /// <returns>选择保存任务</returns>
    public async Task SelectRedisAsync(string code)
    {
        await Db.Updateable<RedisConnectionSetting>().SetColumns(x => x.IsDefault == false)
            .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).ExecuteCommandAsync();
        if (await Db.Updateable<RedisConnectionSetting>().SetColumns(x => x.IsDefault == true)
            .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Code == code && x.Enabled).ExecuteCommandAsync() != 1)
            throw new BusinessException("请保存并启用当前组织的Redis配置", HttpStatusCode.Conflict);
    }
    /// <summary>
    /// 读取当前组织邮件配置 不向接口暴露加密凭据
    /// </summary>
    /// <returns>组织配置集合</returns>
    public Task<List<MailAccount>> MailAccountsAsync() => ReadUtcAsync(Db.Queryable<MailAccount>()
        .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId).OrderBy(x => x.CreatedAt).ToListAsync());
    /// <summary>
    /// 驱动返回的本地时间先转成 UTC 再参与并发版本比较
    /// </summary>
    /// <typeparam name="T">集成实体</typeparam>
    /// <param name="query">数据库读取任务</param>
    /// <returns>带 UTC 版本的记录</returns>
    private static async Task<List<T>> ReadUtcAsync<T>(Task<List<T>> query) where T : BaseEntity, new()
    {
        var rows = await query;
        foreach (var row in rows) BaseRepository<T>.NormalizeUtc(row);
        return rows;
    }
    /// <summary>
    /// 在调用方事务内替换当前组织的默认配置
    /// </summary>
    /// <param name="code">已验证配置编码</param>
    /// <returns>默认标记更新任务</returns>
    public async Task SelectMailAccountAsync(string code)
    {
        await Db.Updateable<MailAccount>().SetColumns(x => x.IsDefault == false)
            .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.IsDefault).ExecuteCommandAsync();
        var affected = await Db.Updateable<MailAccount>().SetColumns(x => x.IsDefault == true)
            .Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId && x.Code == code && x.Enabled && x.VerifiedAt != null).ExecuteCommandAsync();
        if (affected != 1) throw new BusinessException("请先保存并测试邮件配置", HttpStatusCode.Conflict);
    }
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
        // 更新条件携带旧版本 写入时间对齐数据库微秒精度
        BaseRepository<T>.NormalizeUtc(row);
        var expected = row.UpdatedAt;
        row.OrganizationId = organization.RequiredId;
        row.UpdatedAt = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);
        row.UpdateByUserId = actor;
        // 读写复用公共 UTC 规范化 避免序列化时间遗漏时区
        BaseRepository<T>.NormalizeUtc(row);
        if (await GetAsync<T>(row.Id) is not null)
        {
            var affected = await Db.Updateable(row).Where(x => x.Id == row.Id && x.OrganizationId == organization.RequiredId && !x.IsDeleted)
                .WhereIF(expected.HasValue, x => x.UpdatedAt == expected).WhereIF(!expected.HasValue, x => x.UpdatedAt == null).ExecuteCommandAsync();
            if (affected != 1) throw new BusinessException("数据已被其他人修改，请刷新后重试", HttpStatusCode.Conflict);
        }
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
    /// <param name="projection">可选列表字段投影，在 SQL 中排除正文等详情列。</param>
    public async Task<PageResponse<T>> PageAsync<T>(int page, int pageSize, Expression<Func<T, bool>> predicate, string? filters = null,
        Expression<Func<T, T>>? projection = null) where T : BaseEntity, new()
    {
        if (page < 1 || pageSize < 1 || (long)page * pageSize > int.MaxValue) throw new BusinessException("分页参数无效");
        pageSize = Math.Min(pageSize, 100);
        RefAsync<int> total = 0;
        // 公共字段查询负责校验字段和运算符 组织范围及业务固定条件始终保留
        var query = Db.Queryable<T>().Where(x => !x.IsDeleted && x.OrganizationId == organization.RequiredId)
            .Where(predicate);
        var fieldPredicate = FieldCatalog.Predicate<T>(filters, options);
        if (fieldPredicate is not null) query = query.Where(fieldPredicate);
        query = query.OrderBy(x => x.CreatedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc);
        var rows = await (projection is null ? query : query.Select(projection)).ToPageListAsync(page, pageSize, total);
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
    /// 通过状态条件原子更新可编辑草稿 避免与发送操作竞争
    /// </summary>
    /// <param name="row">待保存的实体记录</param>
    /// <param name="actor">操作用户标识</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<bool> UpdateDraftAsync(MailMessageRecord row, long? actor)
    {
        var expected = row.UpdatedAt;
        row.UpdatedAt = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);
        return await Db.Updateable<MailMessageRecord>()
        .SetColumns(x => new MailMessageRecord { To = row.To, Subject = row.Subject, Body = row.Body, Html = row.Html, AttachmentsJson = row.AttachmentsJson, AccountCode = row.AccountCode,
            Status = "Draft", Error = "", IsDeleted = row.IsDeleted, UpdatedAt = row.UpdatedAt, UpdateByUserId = actor })
        .Where(x => x.Id == row.Id && x.OrganizationId == organization.RequiredId && !x.IsDeleted && x.UpdatedAt == expected && (x.Status == "Draft" || x.Status == "Failed")).ExecuteCommandAsync() == 1;
    }
    /// <summary>
    /// 将草稿或失败邮件原子切换为发送中 防止重复提交
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<bool> ClaimMailAsync(long id) => await Db.Updateable<MailMessageRecord>()
        .SetColumns(x => new MailMessageRecord { Status = "Sending", UpdatedAt = DateTime.UtcNow })
        .Where(x => x.Id == id && x.OrganizationId == organization.RequiredId && !x.IsDeleted && (x.Status == "Draft" || x.Status == "Failed")).ExecuteCommandAsync() == 1;
}

/// <summary>
/// 工作台服务聚合结果 不包含连接凭据
/// </summary>
public sealed class IntegrationOverviewCounts
{
    /// <summary>
    /// 是否配置默认邮件账号
    /// </summary>
    public bool MailConfigured { get; set; }
    /// <summary>
    /// 默认邮件账号是否启用
    /// </summary>
    public bool MailEnabled { get; set; }
    /// <summary>
    /// 今日邮件发送成功次数
    /// </summary>
    public int MailSent { get; set; }
    /// <summary>
    /// 今日邮件发送失败次数
    /// </summary>
    public int MailFailed { get; set; }
    /// <summary>
    /// 邮件草稿与失败待发数
    /// </summary>
    public int MailDrafts { get; set; }
    /// <summary>
    /// 任务定义总数
    /// </summary>
    public int JobTotal { get; set; }
    /// <summary>
    /// 启用任务数
    /// </summary>
    public int JobActive { get; set; }
    /// <summary>
    /// 正在运行的任务数
    /// </summary>
    public int JobRunning { get; set; }
    /// <summary>
    /// 今日任务成功次数
    /// </summary>
    public int JobSuccess { get; set; }
    /// <summary>
    /// 今日任务失败次数
    /// </summary>
    public int JobFailed { get; set; }
}
