// 页面路由 /logs/login-logs
// 页面路由 /logs/operation-logs
using API.Common.Repositories;
using API.Common.Services;
using API.Domains.Logs.Entities;
using API.Domains.Platform.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;

namespace API.Domains.Logs.Repositories;

/// <summary>
/// 平台管理员跨组织操作审计查询 分批归并各库而不一次加载全部日志
/// </summary>
/// <param name="factory">数据库连接工厂</param>
/// <param name="context">当前组织上下文</param>
/// <param name="options">框架查询限制</param>
public sealed class CrossOrganizationLogRepository(DatabaseFactory factory, OrganizationContext context, FrameworkOptions options)
{
    /// <summary>
    /// 保持与单库一致的创建时间及主键顺序
    /// </summary>
    /// <param name="input">查询</param>
    /// <returns>合并后的分页</returns>
    public async Task<PageResponse<OperationLog>> PageAsync(PageQuery input)
    {
        input.EnsureValid();
        if (!context.IsAdministrator || context.AllOrganizationIds is not { } ids) throw new BusinessException("没有全部组织查询权限", HttpStatusCode.Forbidden);
        if (input.PageSize > options.MaxPageSize) throw new BusinessException("每页不能超过 {0} 条", HttpStatusCode.BadRequest, options.MaxPageSize);
        var predicate = FieldCatalog.Predicate<OperationLog>(input.Filters, options);
        using var catalog = factory.Create(factory.CatalogName);
        var organizations = await catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.Enabled && x.IsReady && ids.Contains(x.Id)).ToListAsync();
        var cursors = new List<Cursor>();
        var total = 0;
        foreach (var org in organizations)
        {
            using var db = factory.Create(org.DatabaseName);
            var query = db.Queryable<OperationLog>().Where(x => !x.IsDeleted && x.OrganizationId == org.Id);
            if (predicate is not null) query = query.Where(predicate);
            total = checked(total + await query.CountAsync());
            var cursor = new Cursor(org);
            await FillAsync(cursor);
            cursors.Add(cursor);
        }
        var result = new List<OperationLog>();
        var skip = ((long)input.Page - 1) * input.PageSize;
        for (long index = 0; index < skip + input.PageSize; index++)
        {
            var next = cursors.Where(x => x.Rows.Count > 0).OrderByDescending(x => x.Rows.Peek().CreatedAt)
                .ThenBy(x => x.Rows.Peek().Id).FirstOrDefault();
            if (next is null) break;
            var row = next.Rows.Dequeue();
            if (index >= skip) result.Add(BaseRepository<OperationLog>.NormalizeUtc(row)!);
            if (next.Rows.Count == 0 && !next.Finished) await FillAsync(next);
        }
        return new(result, total, input.Page, input.PageSize);

        async Task FillAsync(Cursor cursor)
        {
            using var db = factory.Create(cursor.Organization.DatabaseName);
            var query = db.Queryable<OperationLog>().Where(x => !x.IsDeleted && x.OrganizationId == cursor.Organization.Id);
            if (predicate is not null) query = query.Where(predicate);
            if (cursor.Last is { } last)
                query = query.Where(x => x.CreatedAt < last.CreatedAt || x.CreatedAt == last.CreatedAt && x.Id > last.Id);
            var rows = await query.OrderByDescending(x => x.CreatedAt).OrderBy(x => x.Id).Take(input.PageSize).ToListAsync();
            cursor.Rows = new Queue<OperationLog>(rows);
            cursor.Finished = rows.Count < input.PageSize;
            if (rows.Count > 0) cursor.Last = rows[^1];
        }
    }
    /// <summary>
    /// 单个组织的有界查询游标
    /// </summary>
    /// <param name="organization">目标组织上下文</param>
private sealed class Cursor(Organization organization)
    {
        /// <summary>
        /// 当前日志归并游标所属组织
        /// </summary>
        public Organization Organization { get; } = organization;
        /// <summary>
        /// 当前组织待归并的日志批次
        /// </summary>
        public Queue<OperationLog> Rows { get; set; } = new();
        /// <summary>
        /// 当前游标最近输出的日志 用于稳定排序
        /// </summary>
        public OperationLog? Last { get; set; }
        /// <summary>
        /// 当前组织日志游标是否已全部读取
        /// </summary>
        public bool Finished { get; set; }
    }
}
