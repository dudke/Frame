using API.Common.Entities;
using API.Domains.Personal.Entities;
using API.Domains.Platform.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;
using System.Security.Cryptography;
using System.Text.Json;
using System.Linq.Expressions;
namespace API.Domains.Personal.Repositories;

/// <summary>仅由显式维护命令调用 不修改来源 不在普通请求中核对或修复数据</summary>
public sealed partial class AccountingMigrationRepository
{
    private static readonly Type[] MigratedTypes = [typeof(PersonalAccount), typeof(AccountingCategory), typeof(AccountingEntry), typeof(AccountingAttachment),
        typeof(AccountingCurrency), typeof(AccountingTemplate), typeof(AccountingBudget), typeof(AccountingProfile), typeof(PersonalNotebook), typeof(PersonalNote), typeof(PersonalNoteHistory), typeof(NoteAttachment), typeof(PersonalDictionaryItem),
        typeof(API.Domains.Personal.Couple.Entities.CoupleRelationship), typeof(API.Domains.Personal.Couple.Entities.CoupleRecord), typeof(API.Domains.Personal.Couple.Entities.CoupleInteraction), typeof(API.Domains.Personal.Couple.Entities.CoupleFile), typeof(API.Domains.Personal.Couple.Entities.CoupleDelivery),
        .. typeof(API.Domains.Personal.Couple.Entities.CoupleContent).Assembly.GetTypes().Where(x => !x.IsAbstract && (x.IsSubclassOf(typeof(API.Domains.Personal.Couple.Entities.CoupleContent)) || x.IsSubclassOf(typeof(API.Domains.Personal.Couple.Entities.CoupleInteractionContent))) && x.GetCustomAttributes(typeof(SugarTable), false).Length > 0).OrderBy(x => x.FullName)];
    private void RequireMaintenance()
    {
        if (!configuration.GetValue("PersonalData:Maintenance", false) || !configuration.GetValue("Accounting:EnablePlatformMigration", false))
            throw new BusinessException("请先备份并显式开启个人数据维护和迁移开关", HttpStatusCode.Conflict);
    }
    /// <summary>记账数据迁移：生成迁移计划。</summary>
    /// <returns>操作结果。</returns>
    public async Task<object> PlanAsync()
    {
        using var db = factory.Create(factory.CatalogName);
        var result = new List<object>();
        foreach (var org in await db.Queryable<Organization>().ToListAsync())
        {
            if(!org.IsReady){result.Add(new { source=org.DatabaseName,status="not-ready",requiresReview=true });continue;}
            using var source = factory.Create(org.DatabaseName);
            foreach (var table in Tables.Where(x => x != "personal_dictionary").Append("sys_dictionary"))
            {
                var count = source.DbMaintenance.IsAnyTable(table, false) ? Convert.ToInt64(await source.Ado.GetScalarAsync("SELECT count(*) FROM \"" + table + "\"")) : 0;
                result.Add(new { source = org.DatabaseName, table, count });
            }
            foreach (var profile in await ReadSourceRows<AccountingProfile>(source))
                result.Add(new { source = org.DatabaseName, table = "personal_accounting_profile", id = profile.Id.ToString(), ownerUserId = profile.CreatedByUserId?.ToString(), selectionKey = "PersonalData:DefaultProfileSources:" + profile.CreatedByUserId });
            foreach (var currency in await ReadSourceRows<AccountingCurrency>(source))
                result.Add(new { source = org.DatabaseName, table = "personal_accounting_currency", id = currency.Id.ToString(), ownerUserId = currency.CreatedByUserId?.ToString(), currency.Code, selectionKey = "PersonalData:CurrencySources:" + currency.CreatedByUserId + ":" + currency.Code });
        }
        return result;
    }
    private static async Task<List<T>> TargetRows<T>(SqlSugarClient db, AccountingMigration receipt) where T : BaseEntity, new()
    {
        var ids = JsonSerializer.Deserialize<long[]>(receipt.TargetIdsJson) ?? [];
        if (ids.Length != (receipt.TargetCount >= 0 ? receipt.TargetCount : receipt.SourceCount)) throw new BusinessException("迁移收据缺少关联清单，请先核对", HttpStatusCode.Conflict);
        var rows = new List<T>();
        foreach (var batch in ids.Chunk(200)) rows.AddRange(await db.Queryable<T>().Where(x => batch.Contains(x.Id)).ToListAsync());
        foreach (var row in rows) API.Common.Repositories.BaseRepository<T>.NormalizeUtc(row);
        return rows.OrderBy(x => x.Id).ToList();
    }
    private static async Task<List<T>> ReadSourceRows<T>(SqlSugarClient source) where T : BaseEntity, new()
    {
        var table = typeof(T).GetCustomAttributes(typeof(SugarTable), false).Cast<SugarTable>().Single().TableName;
        if (!source.DbMaintenance.IsAnyTable(table, false)) return [];
        var columns = source.DbMaintenance.GetColumnInfosByTableName(table, false).Select(x => x.DbColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var properties = typeof(T).GetProperties().Where(p=>p.CanWrite&&p.GetCustomAttributes(typeof(SugarColumn),false).Cast<SugarColumn>().FirstOrDefault()?.IsIgnore!=true)
            .Where(p=>columns.Contains(p.GetCustomAttributes(typeof(SugarColumn),false).Cast<SugarColumn>().FirstOrDefault()?.ColumnName is {Length:>0} name?name:JsonNamingPolicy.SnakeCaseLower.ConvertName(p.Name))).ToArray();
        if(!properties.Any(p=>p.Name==nameof(BaseEntity.Id)))throw new BusinessException("历史数据缺少有效主键，请核对后迁移",HttpStatusCode.Conflict);
        var parameter=Expression.Parameter(typeof(T),"row");
        var projection=Expression.Lambda<Func<T,T>>(Expression.MemberInit(Expression.New(typeof(T)),properties.Select(p=>Expression.Bind(p,Expression.Property(parameter,p)))),parameter);
        // 通过实体投影保留 IsJson 列的 ORM 映射 同时兼容旧表缺少新增列的情况
        var rows = await source.Queryable<T>().OrderBy(x=>x.Id).Select(projection).ToListAsync();
        foreach (var row in rows) API.Common.Repositories.BaseRepository<T>.NormalizeUtc(row);
        return rows;
    }
    /// <summary>记账数据迁移：核对迁移记录数量、摘要及文件清单。</summary>
    /// <returns>操作结果。</returns>
    public async Task<object> VerifyAsync()
    {
        using var db = factory.Create(factory.CatalogName);
        var reports = new List<object>();
        foreach (var type in MigratedTypes)
        {
            var task = (Task<object>)GetType().GetMethod(nameof(VerifyTable), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.MakeGenericMethod(type).Invoke(null, [db, factory])!;
            reports.Add(await task);
        }
        await CheckRelations(db);
        reports.Add(await CheckFilesAsync(db));
        foreach (var org in await db.Queryable<Organization>().Where(x => x.IsReady).ToListAsync())
        {
            var expected = await db.Queryable<AccountingMigration>().Where(x => x.SourceDatabase == org.DatabaseName && x.FileManifestDigest != "").Select(x => x.FileManifestDigest).ToListAsync();
            if (expected.Count > 0)
            {
                var actual = await CheckFilesAsync(db, org.Id);
                reports.Add(new { source = org.DatabaseName, filesUnchanged = expected.All(x => x == actual.ManifestDigest) });
            }
        }
        return reports;
    }
    private static async Task<object> VerifyTable<T>(SqlSugarClient db, DatabaseFactory factory) where T : BaseEntity, new()
    {
        var table = typeof(T).GetCustomAttributes(typeof(SugarTable), false).Cast<SugarTable>().Single().TableName;
        var reports = new List<object>();
        foreach (var receipt in await db.Queryable<AccountingMigration>().Where(x => x.SourceTable == table && !x.IsDeleted).ToListAsync())
        {
            var rows = await TargetRows<T>(db, receipt);
            using var source = factory.Create(receipt.SourceDatabase);
            var sourceDigest = receipt.Operation == "typing" ? receipt.SourceDigest : typeof(T) == typeof(PersonalDictionaryItem)
                ? DictionarySourceDigest(await ReadSourceRows<API.Domains.Configuration.Entities.DictionaryItem>(source),await ReadSourceRows<API.Domains.Configuration.Entities.DictionaryType>(source))
                : Digest(await ReadSourceRows<T>(source));
            reports.Add(new { receipt.SourceDatabase, table, receipt.State, receipt.Operation, sourceCount = receipt.SourceCount, expectedCount = receipt.TargetCount, actualCount = rows.Count,
                archivedDefaultCount = typeof(T)==typeof(AccountingProfile)||typeof(T)==typeof(AccountingCurrency)?Math.Max(0,receipt.SourceCount-receipt.TargetCount):0,
                unchanged = MatchesTargetSnapshot(rows, receipt), sourceUnchanged = sourceDigest == receipt.SourceDigest });
        }
        return reports;
    }
    /// <summary>记账数据迁移：从快照恢复迁移数据。</summary>
    public async Task RestoreAsync()
    {
        RequireMaintenance();
        using var db = factory.Create(factory.CatalogName);
        await db.Ado.BeginTranAsync();
        try
        {
            await DatabaseFactory.LockTransactionAsync(db, "accounting:platform");
            await DatabaseFactory.LockTransactionAsync(db, "personal-couple-v1");
            await DatabaseFactory.LockTransactionAsync(db, "personal:dictionary");
            await CheckRestoreDependencies(db);
            foreach (var type in MigratedTypes.Reverse())
            {
                var task = (Task)GetType().GetMethod(nameof(RestoreTable), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.MakeGenericMethod(type).Invoke(null, [db])!;
                await task;
            }
            await db.Ado.CommitTranAsync();
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }
    private static async Task CheckRestoreDependencies(SqlSugarClient db)
    {
        var receipts = await db.Queryable<AccountingMigration>().Where(x => !x.IsDeleted && x.State == "copied").ToListAsync();
        var ids = receipts.GroupBy(x => x.SourceTable).ToDictionary(g => g.Key, g => g.SelectMany(x => JsonSerializer.Deserialize<long[]>(x.TargetIdsJson) ?? []).ToHashSet());
        async Task Check<T,TParent>(Func<T,IEnumerable<long>> references) where T : BaseEntity,new() where TParent : BaseEntity,new()
        {
            var parent = typeof(TParent).GetCustomAttributes(typeof(SugarTable),false).Cast<SugarTable>().Single().TableName;
            var child = typeof(T).GetCustomAttributes(typeof(SugarTable),false).Cast<SugarTable>().Single().TableName;
            if (!ids.TryGetValue(parent,out var parents) || parents.Count == 0) return;
            var imported = ids.GetValueOrDefault(child) ?? [];
            foreach (var row in await db.Queryable<T>().ToListAsync())
                if (!imported.Contains(row.Id) && references(row).Any(parents.Contains)) throw new BusinessException("迁移副本已被后续数据引用，不能自动撤回", HttpStatusCode.Conflict);
        }
        await Check<NoteBookMember,PersonalNotebook>(x => [x.NotebookId]);
        await Check<PersonalNote,PersonalNotebook>(x => x.NotebookId is long id ? [id] : []);
        await Check<PersonalNoteHistory,PersonalNote>(x => [x.NoteId]);
        await Check<NoteAttachment,PersonalNote>(x => [x.NoteId]);
        await Check<AccountingEntry,PersonalAccount>(x => x.ToAccountId is long id ? [x.AccountId,id] : [x.AccountId]);
        await Check<AccountingEntry,AccountingCategory>(x => x.CategoryId is long id ? [id] : []);
        await Check<AccountingCategory,AccountingCategory>(x => x.ParentId is long id ? [id] : []);
        await Check<AccountingAttachment,AccountingEntry>(x => [x.EntryId]);
        await Check<AccountingProfile,PersonalAccount>(x => [x.DefaultAccountId]);
        await Check<AccountingTemplate,PersonalAccount>(x=>TemplateIds(x.Payload,"account"));
        await Check<AccountingTemplate,AccountingCategory>(x=>TemplateIds(x.Payload,"category"));
        await Check<AccountingLedgerSpace,PersonalAccount>(x => [x.AccountId]);
        await Check<API.Domains.Personal.Couple.Entities.CoupleRecord,API.Domains.Personal.Couple.Entities.CoupleRelationship>(x => [x.CoupleId]);
        await Check<API.Domains.Personal.Couple.Entities.CoupleInteraction,API.Domains.Personal.Couple.Entities.CoupleRecord>(x => [x.RecordId]);
        await Check<API.Domains.Personal.Couple.Entities.CoupleFile,API.Domains.Personal.Couple.Entities.CoupleRecord>(x => [x.RecordId]);
        await Check<API.Domains.Personal.Couple.Entities.CoupleDelivery,API.Domains.Personal.Couple.Entities.CoupleRecord>(x => [x.RecordId]);
        await Check<API.Domains.Personal.Couple.Entities.CoupleAlbumContent,API.Domains.Personal.Couple.Entities.CoupleRecord>(x=>x.SelectedIds.Select(value=>long.TryParse(value,out var id)?id:0));
    }
    private static async Task RestoreTable<T>(SqlSugarClient db) where T : BaseEntity, new()
    {
        var table = typeof(T).GetCustomAttributes(typeof(SugarTable), false).Cast<SugarTable>().Single().TableName;
        foreach (var receipt in await db.Queryable<AccountingMigration>().Where(x => x.SourceTable == table && !x.IsDeleted && x.State == "copied").ToListAsync())
        {
            var rows = await TargetRows<T>(db, receipt);
            if (rows.Count != (receipt.TargetCount >= 0 ? receipt.TargetCount : receipt.SourceCount) || receipt.TargetDigest.Length == 0 || !MatchesTargetSnapshot(rows, receipt))
                throw new BusinessException("迁移目标已变化，不能恢复或覆盖", HttpStatusCode.Conflict);
            // 撤回副本不物理删除 来源及审计收据保留 重新迁移须先确认来源和撤回副本均未变化
            if (receipt.Operation == "typing" && receipt.SourceCount > 0)
            {
                var original = JsonSerializer.Deserialize<T[]>(receipt.SourceSnapshotJson) ?? [];
                foreach (var row in original) await db.Updateable(row).Where(x => x.Id == row.Id).ExecuteCommandAsync();
                rows = original.OrderBy(x => x.Id).ToList();
            }
            else foreach (var row in rows) { row.IsDeleted = true; await db.Updateable(row).Where(x => x.Id == row.Id).ExecuteCommandAsync(); }
            receipt.State = "restored"; receipt.UpdatedAt = DateTime.UtcNow; receipt.TargetDigest = Digest(rows);
            await db.Updateable(receipt).ExecuteCommandAsync();
        }
    }
    private sealed record FileVerification(int Files, string ManifestDigest);
    private async Task<FileVerification> CheckFilesAsync(SqlSugarClient db, long? sourceOrganization = null)
    {
        var files = new List<(string Key, long Length)>();
        files.AddRange((await db.Queryable<NoteAttachment>().WhereIF(sourceOrganization != null, x => x.OrganizationId == sourceOrganization).ToListAsync()).Select(x => (x.StorageKey, x.Length)));
        files.AddRange((await db.Queryable<AccountingAttachment>().WhereIF(sourceOrganization != null, x => x.OrganizationId == sourceOrganization).ToListAsync()).Select(x => (x.StorageKey, x.Length)));
        files.AddRange((await db.Queryable<API.Domains.Personal.Couple.Entities.CoupleFile>().WhereIF(sourceOrganization != null, x => x.OrganizationId == sourceOrganization).ToListAsync()).Select(x => (x.StorageKey, x.Length)));
        var root = Path.GetFullPath(configuration["Infrastructure:Storage:LocalRoot"] ?? "storage", environment.ContentRootPath);
        var manifest = new List<object>();
        foreach (var file in files.OrderBy(x => x.Key, StringComparer.Ordinal).ThenBy(x => x.Length))
        {
            if (file.Key.Contains('\\') || file.Key.Split('/').Any(x => x is "" or "." or ".." || x.Contains(':'))) throw new BusinessException("文件标识无效");
            var path = Path.GetFullPath(Path.Combine(root, file.Key));
            if (!path.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new BusinessException("文件标识无效");
            var current = root;
            foreach (var part in new[] { "" }.Concat(file.Key.Split('/')))
            { current = Path.Combine(current, part); if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new BusinessException("不支持链接目录"); }
            if (!File.Exists(path) || new FileInfo(path).Length != file.Length) throw new BusinessException("历史附件缺失或大小不一致，请核对后迁移", HttpStatusCode.Conflict);
            await using var stream = File.OpenRead(path);
            manifest.Add(new { file.Key, file.Length, digest = Convert.ToHexString(await SHA256.HashDataAsync(stream)) });
        }
        return new FileVerification(manifest.Count, Digest(manifest));
    }
}
