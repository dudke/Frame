// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/home
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
// 页面路由 /personal/couple/reminders
using System.Text.Json;
using API.Common.Entities;
using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Repositories;

/// <summary>
/// 业务明细按类型独立存储 公共记录仅保存授权与审计索引
/// </summary>
public static class CoupleContentStore
{
    /// <summary>
    /// 批量装载类型明细 每类最多一次查询 不逐条读取
    /// </summary>
    /// <param name="db">同一事务连接</param>
    /// <param name="rows">已限定数据边界的记录</param>
    /// <returns>装载任务</returns>
    public static async Task Load(SqlSugarClient db, IEnumerable<CoupleRecord> rows)
    {
        foreach (var group in rows.GroupBy(x => x.Kind))
        {
            switch (group.Key)
            {
                case "anniversary": await Load<CoupleAnniversaryContent>(db, group.ToArray()); break;
                case "birthday": await Load<CoupleBirthdayContent>(db, group.ToArray()); break;
                case "period": await Load<CouplePeriodContent>(db, group.ToArray()); break;
                case "pregnancy": await Load<CouplePregnancyContent>(db, group.ToArray()); break;
                case "wish": await Load<CoupleWishContent>(db, group.ToArray()); break;
                case "event": await Load<CoupleEventContent>(db, group.ToArray()); break;
                case "gift": await Load<CoupleGiftContent>(db, group.ToArray()); break;
                case "capsule": await Load<CoupleCapsuleContent>(db, group.ToArray()); break;
                case "question": await Load<CoupleQuestionContent>(db, group.ToArray()); break;
                case "checklist": await Load<CoupleChecklistContent>(db, group.ToArray()); break;
                case "album": await Load<CoupleAlbumContent>(db, group.ToArray()); break;
                case "profile": await Load<CoupleProfileContent>(db, group.ToArray()); break;
                case "memo": await Load<CoupleMemoContent>(db, group.ToArray()); break;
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
    private static async Task Load<T>(SqlSugarClient db, CoupleRecord[] rows) where T : CoupleContent, new()
    {
        var ids = rows.Select(x => x.Id).ToArray();
        var details = await db.Queryable<T>().Where(x => ids.Contains(x.Id)).ToListAsync();
        var index = details.ToDictionary(x => x.Id);
        foreach (var row in rows)
        {
            if (!index.TryGetValue(row.Id, out var detail) || detail.OrganizationId != row.OrganizationId || detail.CreatedByUserId != row.CreatedByUserId)
                throw new InvalidOperationException("共享空间明细缺失或归属不一致");
            var input = JsonSerializer.Deserialize<CoupleInput>(JsonSerializer.Serialize(detail))!;
            if (row.Kind == "period" && input.CycleLength is < 15 or > 60) input.CycleLength = 28;
            input.Visibility = row.Visibility; input.Source = row.Source;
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
    public static Task Save(SqlSugarClient db, CoupleRecord row, bool create) => row.Kind switch
    {
        "anniversary" => Save<CoupleAnniversaryContent>(db, row, create),
        "birthday" => Save<CoupleBirthdayContent>(db, row, create),
        "period" => Save<CouplePeriodContent>(db, row, create),
        "pregnancy" => Save<CouplePregnancyContent>(db, row, create),
        "wish" => Save<CoupleWishContent>(db, row, create),
        "event" => Save<CoupleEventContent>(db, row, create),
        "gift" => Save<CoupleGiftContent>(db, row, create),
        "capsule" => Save<CoupleCapsuleContent>(db, row, create),
        "question" => Save<CoupleQuestionContent>(db, row, create),
        "checklist" => Save<CoupleChecklistContent>(db, row, create),
        "album" => Save<CoupleAlbumContent>(db, row, create),
        "profile" => Save<CoupleProfileContent>(db, row, create),
        "memo" => Save<CoupleMemoContent>(db, row, create),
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
    private static async Task Save<T>(SqlSugarClient db, CoupleRecord row, bool create) where T : CoupleContent, new()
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
            var rows = await db.Queryable<CoupleRecord>().Where(x => !x.ContentMigrated).OrderBy(x => x.Id).Take(200).ToListAsync();
            if (rows.Count == 0) break;
            foreach (var row in rows)
            {
                if (row.RequestFingerprint.Length == 0)
                {
                    row.RequestFingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(row.Payload)));
                    await db.Updateable<CoupleRecord>().SetColumns(x => x.RequestFingerprint == row.RequestFingerprint).Where(x => x.Id == row.Id).ExecuteCommandAsync();
                }
                await Save(db, row, true);
                await db.Updateable<CoupleRecord>().SetColumns(x => x.ContentMigrated == true).Where(x => x.Id == row.Id).ExecuteCommandAsync();
            }
        }
    }
}
