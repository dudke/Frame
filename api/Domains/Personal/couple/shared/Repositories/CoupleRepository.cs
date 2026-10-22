// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/home
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
// 页面路由 /personal/couple/reminders
using API.Authentication.Services;
using API.Common.Entities;
using API.Domains.Personal.Couple.Entities;
using API.Infrastructure;
using SqlSugar;

namespace API.Domains.Personal.Couple.Repositories;

/// <summary>
/// 情侣全局主库仓储 锁覆盖跨组织绑定与解绑后访问
/// </summary>
/// <param name="connections">连接</param>
/// <param name="current">身份</param>
public sealed class CoupleRepository(DatabaseConnections connections, CurrentUser current)
{
    /// <summary>
    /// 分类读取当前组织字典 不读取主库其他组织的业务设置
    /// </summary>
    /// <param name="type">业务字典类型</param>
    /// <param name="code">提交编码</param>
    /// <returns>是否为启用的分类</returns>
    public Task<bool> CategoryEnabled(string type, string code) => connections.Tenant.Queryable<API.Domains.Configuration.Entities.DictionaryItem>()
        .Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == current.OrganizationId && x.Type == type && x.Code == code
            && SqlFunc.Subqueryable<API.Domains.Configuration.Entities.DictionaryType>().Where(t => !t.IsDeleted && t.Enabled && t.OrganizationId == current.OrganizationId && t.Code == x.Type).Any()).AnyAsync();
    /// <summary>
    /// 情侣数据集中主库以保证同一账号跨组织仅有一个有效关系
    /// </summary>
    public SqlSugarClient Db => connections.Catalog;
    /// <summary>
    /// 只读取当前用户的情侣站内消息 不依赖全站消息页截断
    /// </summary>
    /// <param name="ids">已验证收件人的投递主键</param>
    /// <returns>最近五十条</returns>
    public Task<List<API.Domains.Configuration.Entities.UserNotification>> Messages(long[] ids) => connections.Tenant.Queryable<API.Domains.Configuration.Entities.UserNotification>()
        .Where(x => !x.IsDeleted && x.OrganizationId == current.OrganizationId && x.UserId == current.Id && ids.Contains(x.Id))
        .OrderBy(x => x.CreatedAt, OrderByType.Desc).Take(50).ToListAsync();
    /// <summary>
    /// 组织边界查询 不使用个人空间查看他人的授权旁路
    /// </summary>
    /// <typeparam name="T">实体</typeparam>
    /// <returns>当前组织查询</returns>
    public ISugarQueryable<T> Query<T>() where T : BaseEntity, new() => Db.Queryable<T>().Where(x => x.OrganizationId == current.OrganizationId);
    /// <summary>
    /// 在授权索引查询后批量装载独立业务明细
    /// </summary>
    /// <param name="rows">当前组织记录</param>
    /// <returns>装载任务</returns>
    public Task LoadContent(IEnumerable<CoupleRecord> rows) => CoupleContentStore.Load(Db, rows);
    /// <summary>
    /// 批量装载独立互动明细
    /// </summary>
    /// <param name="rows">当前组织互动</param>
    /// <returns>装载任务</returns>
    public Task LoadInteractions(IEnumerable<CoupleInteraction> rows) => CoupleInteractionContentStore.Load(Db, rows);
    /// <summary>
    /// 账号离开原组织后仍可解除本人关系 不读取原组织业务记录
    /// </summary>
    /// <param name="id">关系</param>
    /// <returns>更新数量</returns>
    public Task<int> EndRelationship(long id) => Db.Updateable<CoupleRelationship>().SetColumns(x => new CoupleRelationship { Status = "ended", UpdatedAt = DateTime.UtcNow, UpdateByUserId = current.Id })
        .Where(x => x.Id == id && !x.IsDeleted && x.Status == "active" && (x.FirstUserId == current.Id || x.SecondUserId == current.Id)).ExecuteCommandAsync();
    /// <summary>
    /// 在全局事务锁下执行关系及内容操作 与后台提醒串行一致
    /// </summary>
    /// <typeparam name="T">结果</typeparam>
    /// <param name="action">操作</param>
    /// <returns>结果</returns>
    public async Task<T> Locked<T>(Func<Task<T>> action)
    {
        await Db.Ado.BeginTranAsync();
        try
        {
            await DatabaseFactory.LockTransactionAsync(Db, "personal-couple-v1");
            var result = await action();
            await Db.Ado.CommitTranAsync();
            return result;
        }
        catch { await Db.Ado.RollbackTranAsync(); throw; }
    }
    /// <summary>
    /// 保存归属与操作审计 时间戳截断到数据库微秒
    /// </summary>
    /// <typeparam name="T">实体</typeparam>
    /// <param name="row">记录</param>
    /// <param name="create">新增</param>
    /// <returns>完成任务</returns>
    public async Task Save<T>(T row, bool create) where T : BaseEntity, new()
    {
        var now = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);
        if (create) { row.OrganizationId = current.OrganizationId; row.CreatedByUserId = current.Id; row.CreatedAt = now; }
        row.UpdatedAt = now; row.UpdateByUserId = current.Id;
        if (row is CoupleInteraction interaction)
        {
            await CoupleInteractionContentStore.Save(Db, interaction, create);
            interaction.ContentMigrated = true;
            var content = interaction.Payload; interaction.Payload = "{}";
            try
            {
                if (create) await Db.Insertable(interaction).ExecuteCommandAsync();
                else await Db.Updateable(interaction).IgnoreColumns(x => x.Payload).Where(x => x.Id == interaction.Id && x.OrganizationId == current.OrganizationId).ExecuteCommandAsync();
            }
            finally { interaction.Payload = content; }
            return;
        }
        if (row is CoupleRecord record)
        {
            await CoupleContentStore.Save(Db, record, create);
            record.ContentMigrated = true;
            var content = record.Payload; record.Payload = "{}";
            try
            {
                if (create) await Db.Insertable(record).ExecuteCommandAsync();
                else await Db.Updateable(record).IgnoreColumns(x => x.Payload).Where(x => x.Id == record.Id && x.OrganizationId == current.OrganizationId).ExecuteCommandAsync();
            }
            finally { record.Payload = content; }
            return;
        }
        if (create) await Db.Insertable(row).ExecuteCommandAsync();
        else await Db.Updateable(row).Where(x => x.Id == row.Id && x.OrganizationId == current.OrganizationId).ExecuteCommandAsync();
    }
}
