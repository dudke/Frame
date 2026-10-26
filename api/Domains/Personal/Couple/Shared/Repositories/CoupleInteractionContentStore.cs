// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
using System.Text.Json;
using API.Common.Entities;
using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Repositories;

/// <summary>
/// 业务明细按类型独立存储 公共记录仅保存授权与审计索引
/// </summary>
public static class CoupleInteractionContentStore
{
    /// <summary>
    /// 批量装载类型明细 每类最多一次查询 不逐条读取
    /// </summary>
    /// <param name="db">同一事务连接</param>
    /// <param name="rows">已限定数据边界的记录</param>
    /// <returns>装载任务</returns>
    public static async Task Load(SqlSugarClient db, IEnumerable<CoupleInteraction> rows)
    {
        foreach (var group in rows.GroupBy(x => x.Kind))
        {
            switch (group.Key)
            {
                case "answer": await Load<CoupleAnswerContent>(db, group.ToArray()); break;
                case "skip": await Load<CoupleSkipContent>(db, group.ToArray()); break;
                case "rsvp": await Load<CoupleRsvpContent>(db, group.ToArray()); break;
                case "item": await Load<CoupleItemContent>(db, group.ToArray()); break;

                default: throw new InvalidOperationException("记录类型无效");
            }
        }
    }
    /// <summary>
    /// 按独立表批量装载并阻止缺失明细被当成空内容
    /// </summary>
    /// <typeparam name="T">业务明细实体</typeparam>
    /// <param name="db">事务连接</param>
    /// <param name="rows">同类型记录</param>
    /// <returns>装载任务</returns>
    private static async Task Load<T>(SqlSugarClient db, CoupleInteraction[] rows) where T : CoupleInteractionContent, new()
    {
        var ids = rows.Select(x => x.Id).ToArray();
        var details = await db.Queryable<T>().Where(x => ids.Contains(x.Id)).ToListAsync();
        var index = details.ToDictionary(x => x.Id);
        foreach (var row in rows)
        {
            if (!index.TryGetValue(row.Id, out var detail) || detail.OrganizationId != row.OrganizationId || detail.CreatedByUserId != row.CreatedByUserId)
                throw new InvalidOperationException("共享空间明细缺失或归属不一致");
            var input = JsonSerializer.Deserialize<CoupleInteractionInput>(JsonSerializer.Serialize(detail))!;
            input.ClientRequestId = row.ClientRequestId; input.Revision = row.Revision;
            row.Payload = JsonSerializer.Serialize(input);
        }
    }
    /// <summary>
    /// 根据功能类型写入专属字段 调用方必须持有业务事务锁
    /// </summary>
    /// <param name="db">事务连接</param>
    /// <param name="row">记录与已校验内容</param>
    /// <param name="create">是否创建</param>
    /// <returns>保存任务</returns>
    public static Task Save(SqlSugarClient db, CoupleInteraction row, bool create) => row.Kind switch
    {
        "answer" => Save<CoupleAnswerContent>(db, row, create),
        "skip" => Save<CoupleSkipContent>(db, row, create),
        "rsvp" => Save<CoupleRsvpContent>(db, row, create),
        "item" => Save<CoupleItemContent>(db, row, create),

        _ => throw new InvalidOperationException("记录类型无效")
    };
    /// <summary>
    /// 复制公共审计并写入业务字段 不产生第二份随机主键
    /// </summary>
    /// <typeparam name="T">明细类型</typeparam>
    /// <param name="db">事务连接</param>
    /// <param name="row">索引记录</param>
    /// <param name="create">新增标志</param>
    /// <returns>保存任务</returns>
    private static async Task Save<T>(SqlSugarClient db, CoupleInteraction row, bool create) where T : CoupleInteractionContent, new()
    {
        var detail = JsonSerializer.Deserialize<T>(row.Payload) ?? throw new InvalidOperationException("共享空间正文无效");
        foreach (var property in typeof(BaseEntity).GetProperties()) property.SetValue(detail, property.GetValue(row));
        if (create) await db.Insertable(detail).ExecuteCommandAsync();
        else if (await db.Updateable(detail).Where(x => x.Id == row.Id && x.OrganizationId == row.OrganizationId).ExecuteCommandAsync() != 1)
            throw new InvalidOperationException("共享空间明细缺失或归属不一致");
    }
    /// <summary>
    /// 分批迁移旧正文 保留原主键 软删除 审计和附件关联
    /// </summary>
    /// <param name="db">结构同步事务连接</param>
    /// <returns>迁移任务</returns>
    public static async Task Migrate(SqlSugarClient db)
    {
        while (true)
        {
            var rows = await db.Queryable<CoupleInteraction>().Where(x => !x.ContentMigrated).OrderBy(x => x.Id).Take(200).ToListAsync();
            if (rows.Count == 0) break;
            foreach (var row in rows)
            {
                row.RequestFingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(row.Payload)));
                await Save(db, row, true);
                await db.Updateable<CoupleInteraction>().SetColumns(x => x.RequestFingerprint == row.RequestFingerprint).Where(x => x.Id == row.Id).ExecuteCommandAsync();
                await db.Updateable<CoupleInteraction>().SetColumns(x => x.ContentMigrated == true).Where(x => x.Id == row.Id).ExecuteCommandAsync();
            }
        }
    }
}
