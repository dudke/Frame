using API.Domains.Platform.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Platform.Repositories;
/// <summary>
/// 主库组织申请仓储 审核连接锁覆盖整个组织创建过程
/// </summary>
/// <param name="factory">主库工厂</param>
public sealed class OrganizationApplicationsRepository(DatabaseFactory factory)
{
    /// <summary>组织申请：读取本人提交的申请。</summary>
    /// <param name="user">用户标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> MineAsync(long user)
    {
        using var db = factory.Create(factory.CatalogName);
        return await db.Queryable<OrganizationApplication>().Where(x => x.OwnerUserId == user && !x.IsDeleted).OrderBy(x => x.CreatedAt, OrderByType.Desc).Take(50)
            .Select(x => new { x.Id, x.OrganizationName, x.OrganizationCode, x.Status, x.ReviewNote, x.CreatedAt, x.ReviewedAt }).ToListAsync();
    }
    /// <summary>
    /// 串行预留组织编码和账号 包含未处理申请
    /// </summary>
    /// <param name="row">验证后的申请</param>
    /// <returns>保存任务</returns>
    public async Task InsertAsync(OrganizationApplication row)
    {
        using var db = factory.Create(factory.CatalogName);
        await db.Ado.BeginTranAsync();
        try
        {
            await db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(hashtext('organization-applications'))");
            if (await db.Queryable<OrganizationApplication>().Where(x => !x.IsDeleted && x.Status != "rejected"
                && (x.OrganizationCode == row.OrganizationCode || x.UserName.ToUpper() == row.UserName.ToUpper() && (!row.ExistingAccount || x.Status != "approved"))).AnyAsync()) throw new BusinessException("该组织或账号已有申请记录");
            if (await db.Queryable<Organization>().Where(x => x.Code == row.OrganizationCode).AnyAsync())
                throw new BusinessException("组织编码已存在，请更换后提交");
            await db.Insertable(row).ExecuteCommandAsync();
            await db.Ado.CommitTranAsync();
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }
    /// <summary>
    /// 获取审核会话锁 连接关闭后自动释放 不在组织建库事务中持锁
    /// </summary>
    /// <param name="id">申请标识</param>
    /// <returns>调用方必须释放的连接</returns>
    public async Task<SqlSugarClient> LockAsync(long id)
    {
        var db = factory.Create(factory.CatalogName);
        try
        {
            db.CurrentConnectionConfig.IsAutoCloseConnection = false;
            if (!Convert.ToBoolean(await db.Ado.GetScalarAsync("SELECT pg_try_advisory_lock(@id)", new { id }))) throw new BusinessException("申请正在处理中");
            return db;
        }
        catch { db.Dispose(); throw; }
    }
    /// <summary>
    /// 读取申请记录
    /// </summary>
    /// <param name="id">标识</param>
    /// <returns>申请</returns>
    public async Task<OrganizationApplication> GetAsync(long id)
    {
        using var db = factory.Create(factory.CatalogName);
        return await db.Queryable<OrganizationApplication>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync() ?? throw new BusinessException("申请不存在");
    }
    /// <summary>
    /// 保存申请状态
    /// </summary>
    /// <param name="row">申请</param>
    /// <returns>保存任务</returns>
    public async Task SaveAsync(OrganizationApplication row)
    {
        using var db = factory.Create(factory.CatalogName);
        await db.Updateable(row).ExecuteCommandAsync();
    }
    /// <summary>
    /// 查询平台申请列表
    /// </summary>
    /// <param name="query">标准查询分页</param>
    /// <param name="options">查询限制</param>
    /// <returns>当前页及总数</returns>
    public async Task<object> PageAsync(PageQuery query, FrameworkOptions options)
    {
        query.EnsureValid();
        if (query.PageSize > options.MaxPageSize) throw new BusinessException("每页数量超过配置限制");
        using var db = factory.Create(factory.CatalogName);
        var source = db.Queryable<OrganizationApplication>().Where(x => !x.IsDeleted);
        var predicate = FieldCatalog.Predicate<OrganizationApplication>(query.Filters, options);
        if (predicate is not null) source = source.Where(predicate);
        var total = await source.CountAsync();
        var rows = await source.OrderByDescending(x => x.CreatedAt).ToPageListAsync(query.Page, query.PageSize);
        return new { items = rows, total, page = query.Page, pageSize = query.PageSize };
    }
}
