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
/// <param name="dictionaries">个人字典仓储。</param>
/// <param name="configuration">应用配置。</param>
/// <param name="migration">记账迁移仓储。</param>
public sealed class CoupleRepository(DatabaseConnections connections, CurrentUser current, API.Domains.Personal.Repositories.PersonalDictionaryRepository dictionaries, IConfiguration configuration, API.Domains.Personal.Repositories.AccountingMigrationRepository migration)
{
    private readonly List<Func<Task>> afterCommit = [];
    /// <summary>注册事务成功后执行的通知；回调负责记录失败并由持久化消息补偿。</summary>
    public void AfterCommit(Func<Task> action) => afterCommit.Add(action);
    private readonly Dictionary<(string Type,long Space),Task<Dictionary<string,string>>> categoryNames=[];
    public async Task<object> Invitations(long userId) => await Db.Queryable<CoupleRelationship>()
        .InnerJoin<API.Domains.SystemManagement.Entities.User>((r,u) => r.FirstUserId == u.Id)
        .Where((r,u) => !r.IsDeleted && r.SecondUserId == userId && r.Status == "pending" && r.ExpiresAt > DateTime.UtcNow && !u.IsDeleted && u.Enabled)
        .OrderBy((r,u) => r.Id,OrderByType.Desc).Select((r,u) => new {r.Id,firstName=u.DisplayName,r.ExpiresAt}).Take(100).ToListAsync();
    /// <summary>
    /// 分类读取当前组织字典 不读取主库其他组织的业务设置
    /// </summary>
    /// <param name="type">业务字典类型</param>
    /// <param name="code">提交编码</param>
    /// <returns>是否为启用的分类</returns>
    public async Task<bool> CategoryEnabled(string type, string code) => (await dictionaries.OptionsAsync(type, current.Id, new API.Tools.Common.DorpQuery { Code = code })).Length > 0;
    /// <summary>共享空间：读取共享空间分类名称。</summary>
    /// <param name="type">类型。</param>
    /// <param name="code">业务编码。</param>
    /// <param name="space">共享空间标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<string> CategoryName(string type,string code,long space)
    {
        if (code.Length==0)return "";
        if(!categoryNames.TryGetValue((type,space),out var task))categoryNames[(type,space)]=task=LoadCategoryNames(type,space);
        return (await task).GetValueOrDefault(code,code);
    }
    private async Task<Dictionary<string,string>> LoadCategoryNames(string type,long space)
    {
        var defaults=await Db.Queryable<API.Domains.Configuration.Entities.DictionaryItem>().Where(x=>x.OrganizationId==0&&x.Type==type&&!x.IsDeleted).ToListAsync();
        var names=defaults.ToDictionary(x=>x.Code,x=>x.Name);
        foreach(var item in await dictionaries.ItemsAsync(type,current.Id,space==0?null:space))names[item.Code]=item.Name;
        return names;
    }
    /// <summary>
    /// 情侣数据集中主库以保证同一账号跨组织仅有一个有效关系
    /// </summary>
    public SqlSugarClient Db => connections.Catalog;
    /// <summary>
    /// 只读取当前用户的情侣站内消息 不依赖全站消息页截断
    /// </summary>
    /// <param name="ids">已验证收件人的投递主键</param>
    /// <returns>最近五十条</returns>
    public async Task<object> Messages(long[] ids)
    {
        var deliveries = await Db.Queryable<CoupleDelivery>().Where(x => !x.IsDeleted && x.UserId == current.Id && ids.Contains(x.Id))
        .Where(x => !x.DeliveryKey.StartsWith("question:") || SqlFunc.Subqueryable<CoupleRecord>()
            .Where(r => r.Id == x.RecordId && !r.IsDeleted && r.Kind == "question" && r.Visibility == "shared"
                && SqlFunc.Subqueryable<CoupleRelationship>().Where(p => p.Id == r.CoupleId && !p.IsDeleted && p.Status == "active"
                    && (p.FirstUserId == current.Id || p.SecondUserId == current.Id)).Any()).Any()).OrderBy(x => x.CreatedAt, OrderByType.Desc).Take(50).ToListAsync();
        var recordIds = deliveries.Select(x => x.RecordId).Distinct().ToArray();
        var records = recordIds.Length == 0 ? new Dictionary<long, string>() : (await Db.Queryable<CoupleRecord>()
            .Where(x => recordIds.Contains(x.Id) && !x.IsDeleted).Select(x => new { x.Id, x.Kind }).ToListAsync()).ToDictionary(x => x.Id, x => x.Kind);
        return deliveries.Select(x => new { id = x.Id.ToString(), userId = x.UserId.ToString(), title = x.DeliveryKey.StartsWith("question:") ? "邀请回答" : "共享空间提醒", content = x.Content, createdAt = x.CreatedAt, readAt = x.ReadAt, targetUrl = ReminderTarget(x.RecordId, records.GetValueOrDefault(x.RecordId)) }).ToList();
    }
    // 仅生成已知页面；页面详情仍校验记录及当前共享关系的访问权限。
    private static string ReminderTarget(long id, string? kind)
    {
        var group = kind switch { "anniversary" or "birthday" or "event" => "calendar", "wish" or "gift" => "plans", "album" or "capsule" or "question" or "period" or "pregnancy" or "profile" => kind, _ => "" };
        return group.Length == 0 ? "" : "/pages/personal/couple/" + group + "/index?id=" + id + "&tab=" + kind;
    }
    /// <summary>共享空间：将提醒标记为已读。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public Task<int> ReadReminder(long id) => Db.Updateable<CoupleDelivery>().SetColumns(x => new CoupleDelivery { ReadAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow, UpdateByUserId = current.Id })
        .Where(x => x.Id == id && x.UserId == current.Id && !x.IsDeleted && x.ReadAt == null).ExecuteCommandAsync();
    /// <summary>
    /// 组织边界查询 不使用个人空间查看他人的授权旁路
    /// </summary>
    /// <typeparam name="T">实体</typeparam>
    /// <returns>当前组织查询</returns>
    public ISugarQueryable<T> Query<T>() where T : BaseEntity, new()
    {
        if (typeof(T) == typeof(CoupleRelationship)) return (ISugarQueryable<T>)(object)Db.Queryable<CoupleRelationship>().Where(x => x.FirstUserId == current.Id || x.SecondUserId == current.Id);
        if (typeof(T) == typeof(CoupleRecord)) return (ISugarQueryable<T>)(object)Db.Queryable<CoupleRecord>().Where(x =>
            x.CreatedByUserId == current.Id || x.Kind != "memo" && (x.Kind != "question" || x.Visibility == "shared")
            && SqlFunc.Subqueryable<CoupleRelationship>().Where(p => p.Id == x.CoupleId && !p.IsDeleted && (p.Status == "active" || p.Status == "ended") && (p.FirstUserId == current.Id || p.SecondUserId == current.Id)).Any());
        if (typeof(T) == typeof(CoupleDelivery)) return Db.Queryable<T>().Where(x => SqlFunc.Subqueryable<CoupleDelivery>().Where(d => d.Id == x.Id && d.UserId == current.Id).Any());
        // 附件及互动不提供独立内容入口 服务必须再次校验所属记录及生命周期
        if (typeof(T) == typeof(CoupleFile) || typeof(T) == typeof(CoupleInteraction)) return Db.Queryable<T>();
        throw new InvalidOperationException("不支持的共享空间查询类型");
    }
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
        if (configuration.GetValue("PersonalData:Maintenance", false)) throw new API.Tools.Common.BusinessException("个人空间正在维护，请稍后重试", HttpStatusCode.ServiceUnavailable);
        await migration.EnsureCoupleReadyAsync();
        if (await Db.Queryable<CoupleRecord>().Where(x => !x.ContentMigrated).AnyAsync() || await Db.Queryable<CoupleInteraction>().Where(x => !x.ContentMigrated).AnyAsync())
            throw new API.Tools.Common.BusinessException("共享空间历史内容待迁移，请管理员核对后授权迁移", HttpStatusCode.Conflict);
        await Db.Ado.BeginTranAsync();
        try
        {
            await DatabaseFactory.LockTransactionAsync(Db, "personal-couple-v1");
            var result = await action();
            await Db.Ado.CommitTranAsync();
            foreach (var callback in afterCommit) await callback();
            afterCommit.Clear();
            return result;
        }
        catch { afterCommit.Clear(); await Db.Ado.RollbackTranAsync(); throw; }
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
        if (create) { row.OrganizationId = null; row.CreatedByUserId = current.Id; row.CreatedAt = now; }
        row.UpdatedAt = now; row.UpdateByUserId = current.Id;
        if (row is CoupleInteraction interaction)
        {
            await CoupleInteractionContentStore.Save(Db, interaction, create);
            interaction.ContentMigrated = true;
            var content = interaction.Payload; interaction.Payload = "{}";
            try
            {
                if (create) await Db.Insertable(interaction).ExecuteCommandAsync();
                else await Db.Updateable(interaction).IgnoreColumns(x => x.Payload).Where(x => x.Id == interaction.Id && x.OrganizationId == row.OrganizationId).ExecuteCommandAsync();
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
                else await Db.Updateable(record).IgnoreColumns(x => x.Payload).Where(x => x.Id == record.Id && x.OrganizationId == row.OrganizationId).ExecuteCommandAsync();
            }
            finally { record.Payload = content; }
            return;
        }
        if (create) await Db.Insertable(row).ExecuteCommandAsync();
        else await Db.Updateable(row).Where(x => x.Id == row.Id && x.OrganizationId == row.OrganizationId).ExecuteCommandAsync();
    }
}
