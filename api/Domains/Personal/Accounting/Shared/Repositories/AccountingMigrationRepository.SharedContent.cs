using API.Common.Entities;
using API.Domains.Personal.Entities;
using API.Domains.Personal.Couple.Entities;
using API.Domains.Personal.Couple.Repositories;
using API.Tools.Common;
using SqlSugar;
using System.Text.Json;
namespace API.Domains.Personal.Repositories;

public sealed partial class AccountingMigrationRepository
{
    private sealed record UpgradeReceipt(Type Type, AccountingMigration Receipt, long[] ParentIds);
    private async Task UpgradeSharedContentAsync(SqlSugarClient db)
    {
        var types = MigratedTypes.Where(x => x.Namespace == "API.Domains.Personal.Couple.Entities").ToArray();
        foreach (var type in types)
            await (Task)typeof(AccountingMigrationRepository).GetMethod(nameof(ReplayTypedTable), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.MakeGenericMethod(type).Invoke(null, [db])!;
        await UpgradeSharedNotificationsAsync(db);
        var records = await db.Queryable<CoupleRecord>().Where(x => !x.ContentMigrated).Select(x => x.Id).ToListAsync();
        var interactions = await db.Queryable<CoupleInteraction>().Where(x => !x.ContentMigrated).Select(x => x.Id).ToListAsync();
        if (records.Count == 0 && interactions.Count == 0) return;
        var sourceGroups = new Dictionary<string, HashSet<long>>();
        var assigned = new HashSet<long>();
        var parentTables = new[] { "personal_couple_record", "personal_couple_interaction" };
        foreach (var receipt in await db.Queryable<AccountingMigration>().Where(x => parentTables.Contains(x.SourceTable) && x.Operation == "copy" && x.State == "copied").ToListAsync())
        {
            var ids = (JsonSerializer.Deserialize<long[]>(receipt.TargetIdsJson) ?? []).Where(id => records.Contains(id) || interactions.Contains(id)).ToArray();
            if (ids.Length == 0) continue;
            if (!sourceGroups.TryGetValue(receipt.SourceDatabase, out var group)) sourceGroups[receipt.SourceDatabase] = group = [];
            group.UnionWith(ids); assigned.UnionWith(ids);
        }
        var existing = records.Concat(interactions).Where(id => !assigned.Contains(id)).ToArray();
        if (existing.Length > 0) sourceGroups[factory.CatalogName] = existing.ToHashSet();
        var pending = new List<UpgradeReceipt>();
        foreach (var group in sourceGroups)
        foreach (var type in types.Where(x => x == typeof(CoupleRecord) || x == typeof(CoupleInteraction) || x.IsSubclassOf(typeof(CoupleContent)) || x.IsSubclassOf(typeof(CoupleInteractionContent))))
        {
            var task = (Task<AccountingMigration>)typeof(AccountingMigrationRepository).GetMethod(nameof(CaptureUpgrade), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
                .MakeGenericMethod(type).Invoke(null, [db, group.Key, group.Value.ToArray()])!;
            pending.Add(new UpgradeReceipt(type, await task, group.Value.ToArray()));
        }
        await CoupleContentStore.Migrate(db);
        await CoupleInteractionContentStore.Migrate(db);
        foreach (var item in pending)
            await (Task)typeof(AccountingMigrationRepository).GetMethod(nameof(FinishUpgrade), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
                .MakeGenericMethod(item.Type).Invoke(null, [db, item.Receipt, item.ParentIds])!;
    }
    private async Task UpgradeSharedNotificationsAsync(SqlSugarClient db)
    {
        var changes = new Dictionary<long,API.Domains.Configuration.Entities.UserNotification>();
        var deliveries = await db.Queryable<CoupleDelivery>().Where(x => x.Content == "").ToListAsync();
        foreach (var org in await db.Queryable<API.Domains.Platform.Entities.Organization>().Where(x => x.IsReady).ToListAsync())
        {
            var candidates = deliveries.Where(x => x.OrganizationId == org.Id).ToDictionary(x => x.Id);
            if (candidates.Count == 0) continue;
            using var source = factory.Create(org.DatabaseName);
            if (!source.DbMaintenance.IsAnyTable("sys_notification", false)) continue;
            foreach (var batch in candidates.Keys.Chunk(200))
            foreach (var message in await source.Queryable<API.Domains.Configuration.Entities.UserNotification>().Where(x => batch.Contains(x.Id))
                .Select(x => new API.Domains.Configuration.Entities.UserNotification { Id = x.Id, UserId = x.UserId, Content = x.Content, ReadAt = x.ReadAt, IsDeleted = x.IsDeleted }).ToListAsync())
            {
                if (candidates[message.Id].UserId != message.UserId) throw new BusinessException("共享历史关联或参与者归属不一致，请人工核对", HttpStatusCode.Conflict);
                changes[message.Id] = message;
            }
        }
        if (changes.Count == 0) return;
        var groups = new Dictionary<string,HashSet<long>>();
        var assigned = new HashSet<long>();
        foreach (var receipt in await db.Queryable<AccountingMigration>().Where(x => x.SourceTable == "personal_couple_delivery" && x.Operation == "copy" && x.State == "copied").ToListAsync())
        {
            var ids = (JsonSerializer.Deserialize<long[]>(receipt.TargetIdsJson) ?? []).Where(changes.ContainsKey).ToArray();
            if (ids.Length == 0) continue;
            groups[receipt.SourceDatabase] = ids.ToHashSet(); assigned.UnionWith(ids);
        }
        var existing = changes.Keys.Where(id => !assigned.Contains(id)).ToArray();
        if (existing.Length > 0) groups[factory.CatalogName] = existing.ToHashSet();
        foreach (var group in groups)
        {
            var receipt = await CaptureUpgrade<CoupleDelivery>(db, group.Key, group.Value.ToArray());
            foreach (var row in deliveries.Where(x => group.Value.Contains(x.Id)))
            {
                var message = changes[row.Id]; row.Content = message.Content; row.ReadAt ??= message.ReadAt; row.IsDeleted |= message.IsDeleted;
                await db.Updateable(row).Where(x => x.Id == row.Id).ExecuteCommandAsync();
            }
            await FinishUpgrade<CoupleDelivery>(db, receipt, group.Value.ToArray());
        }
    }
    private static async Task<List<T>> RowsByIds<T>(SqlSugarClient db, IEnumerable<long> ids) where T : BaseEntity, new()
    {
        var rows = new List<T>();
        foreach (var batch in ids.Distinct().Chunk(200)) rows.AddRange(await db.Queryable<T>().Where(x => batch.Contains(x.Id)).ToListAsync());
        foreach (var row in rows) API.Common.Repositories.BaseRepository<T>.NormalizeUtc(row);
        return rows.OrderBy(x => x.Id).ToList();
    }
    private static async Task<AccountingMigration> CaptureUpgrade<T>(SqlSugarClient db, string source, long[] parents) where T : BaseEntity, new()
    {
        var table = typeof(T).GetCustomAttributes(typeof(SugarTable), false).Cast<SugarTable>().Single().TableName;
        var receipt = await db.Queryable<AccountingMigration>().Where(x => x.SourceDatabase == source && x.SourceTable == table).FirstAsync();
        if (receipt != null)
        {
            if (receipt.State != "copied" || Digest(await TargetRows<T>(db, receipt)) != receipt.TargetDigest)
                throw new BusinessException("迁移目标已变化，不能恢复或覆盖", HttpStatusCode.Conflict);
            if (receipt.Operation == "typing") throw new BusinessException("共享历史出现新的未迁移内容，请人工核对", HttpStatusCode.Conflict);
            return receipt;
        }
        var original = await RowsByIds<T>(db, parents);
        receipt = new AccountingMigration { SourceDatabase = source, SourceTable = table, Operation = "typing", SourceCount = original.Count,
            SourceDigest = Digest(original), SourceSnapshotJson = JsonSerializer.Serialize(original), TargetCount = original.Count,
            TargetDigest = Digest(original), TargetSnapshotJson = JsonSerializer.Serialize(original), TargetIdsJson = JsonSerializer.Serialize(original.Select(x => x.Id).ToArray()) };
        await db.Insertable(receipt).ExecuteCommandAsync();
        return receipt;
    }
    private static async Task FinishUpgrade<T>(SqlSugarClient db, AccountingMigration receipt, long[] parents) where T : BaseEntity, new()
    {
        var ids = (JsonSerializer.Deserialize<long[]>(receipt.TargetIdsJson) ?? []).Concat(parents);
        var rows = await RowsByIds<T>(db, ids);
        receipt.TargetCount = rows.Count; receipt.TargetIdsJson = JsonSerializer.Serialize(rows.Select(x => x.Id).ToArray());
        receipt.TargetDigest = Digest(rows); receipt.TargetSnapshotJson = JsonSerializer.Serialize(rows);
        await db.Updateable(receipt).ExecuteCommandAsync();
    }
    private static async Task ReplayTypedTable<T>(SqlSugarClient db) where T : BaseEntity, new()
    {
        var table = typeof(T).GetCustomAttributes(typeof(SugarTable), false).Cast<SugarTable>().Single().TableName;
        foreach (var receipt in await db.Queryable<AccountingMigration>().Where(x => x.SourceTable == table && x.Operation == "typing" && x.State == "restored").ToListAsync())
        {
            if (Digest(await TargetRows<T>(db, receipt)) != receipt.TargetDigest) throw new BusinessException("迁移目标已变化，不能恢复或覆盖", HttpStatusCode.Conflict);
            var rows = JsonSerializer.Deserialize<T[]>(receipt.TargetSnapshotJson) ?? [];
            if (rows.Length != receipt.TargetCount) throw new BusinessException("迁移收据缺少关联清单，请先核对", HttpStatusCode.Conflict);
            foreach (var row in rows) await db.Updateable(row).Where(x => x.Id == row.Id).ExecuteCommandAsync();
            receipt.State = "copied"; receipt.TargetDigest = Digest(rows.OrderBy(x => x.Id));
            await db.Updateable(receipt).ExecuteCommandAsync();
        }
    }
}
