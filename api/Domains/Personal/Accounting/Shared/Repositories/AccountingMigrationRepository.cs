using API.Common.Entities;
using API.Domains.Personal.Entities;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace API.Domains.Personal.Repositories;
/// <summary>显式开关控制平台库迁移 来源保留 按表记录数量和摘要 可重试 遇到主键或个人默认配置冲突立即回滚</summary>
public sealed partial class AccountingMigrationRepository(DatabaseFactory factory, IConfiguration configuration, IWebHostEnvironment environment)
{
    private Task? readiness;
    private Task? coupleReadiness;
    /// <summary>业务请求只检查迁移状态 配置开关不能使普通读取自动修改历史数据</summary>
    public Task EnsureReadyAsync() => readiness ??= ProcessAsync(false);
    /// <summary>共享空间只等待自身历史数据及空间字典迁移。</summary>
    public Task EnsureCoupleReadyAsync() => coupleReadiness ??= ProcessAsync(false, coupleOnly: true);

    /// <summary>仅供明确授权后的维护流程调用 不注册为启动任务或普通业务接口</summary>
    public Task MigrateAsync() => ProcessAsync(true);

    private async Task ProcessAsync(bool migrate, bool coupleOnly = false)
    {
        if (migrate) RequireMaintenance();
        else if (configuration.GetValue("PersonalData:Maintenance", false)) throw new BusinessException("个人空间正在维护，请稍后重试", HttpStatusCode.ServiceUnavailable);
        using var target = factory.Create(factory.CatalogName);
        if(migrate && await target.Queryable<Organization>().Where(x=>!x.IsReady).AnyAsync())throw new BusinessException("存在尚未就绪的组织数据库，请先核对迁移范围",HttpStatusCode.Conflict);
        if (migrate) await RequireDefaultSelectionsAsync(target);
        var organizations = await target.Queryable<Organization>().Where(x => x.IsReady).Select(x => new { x.Id, x.DatabaseName }).ToListAsync();
        // 批量核对持久化迁移凭据 已迁移组织不再逐个查询或创建来源连接
        var names = organizations.Select(x => x.DatabaseName).ToArray();
        var requiredTables = coupleOnly
            ? TableNames(MigratedTypes.Where(type => type.Namespace == "API.Domains.Personal.Couple.Entities"))
            : Tables;
        var completed = new HashSet<string>(StringComparer.Ordinal);
        var completedTables = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        if (!migrate && names.Length > 0)
        {
            var receipts = await target.Queryable<AccountingMigration>().Where(x => names.Contains(x.SourceDatabase) && !x.IsDeleted && x.State == "copied")
                .Select(x => new { x.SourceDatabase, x.SourceTable }).ToListAsync();
            foreach (var group in receipts.GroupBy(x => x.SourceDatabase))
            {
                var tables = group.Select(x => x.SourceTable).ToHashSet(StringComparer.Ordinal);
                completedTables[group.Key] = tables;
                if (requiredTables.All(tables.Contains) && (!coupleOnly || tables.Contains("personal_dictionary"))) completed.Add(group.Key);
            }
        }
        foreach (var organization in organizations)
        {
            if (!migrate && completed.Contains(organization.DatabaseName)) continue;
            using var source = factory.Create(organization.DatabaseName);
            completedTables.TryGetValue(organization.DatabaseName, out var copiedTables);
            var hasData = false;
            foreach (var table in requiredTables)
            {
                // 来源副本按设计保留；新增空表缺少收据不应让已迁移的旧表重新阻塞业务。
                if (!migrate && copiedTables?.Contains(table) == true) continue;
                if (source.DbMaintenance.IsAnyTable(table, false) && Convert.ToBoolean(await source.Ado.GetScalarAsync("SELECT EXISTS (SELECT 1 FROM \"" + table + "\" LIMIT 1)"))) { hasData = true; break; }
            }
            // 新组织中的内置字典不代表存在历史个人数据 加入新组织不能重新触发个人迁移
            if (!hasData && (migrate || copiedTables?.Contains("personal_dictionary") != true) && source.DbMaintenance.IsAnyTable("sys_dictionary", false))
                hasData = (!coupleOnly && (await target.Queryable<PersonalNote>().Where(x=>x.OrganizationId==organization.Id).AnyAsync()
                    || await target.Queryable<PersonalNoteHistory>().Where(x=>x.OrganizationId==organization.Id).AnyAsync()))
                    || await target.Queryable<API.Domains.Personal.Couple.Entities.CoupleRelationship>().Where(x=>x.OrganizationId==organization.Id).AnyAsync();
            if (!hasData) continue;
            if (coupleOnly) throw new BusinessException("共享空间历史数据待迁移，请管理员备份后授权迁移；原数据仍保留", HttpStatusCode.Conflict);
            if (!migrate || !configuration.GetValue("Accounting:EnablePlatformMigration", false)) throw new BusinessException("记账数据待迁移至平台库，请管理员备份后授权迁移；原数据仍保留", HttpStatusCode.Conflict);
            await target.Ado.BeginTranAsync();
            await source.Ado.BeginTranAsync();
            try
            {
                await DatabaseFactory.LockTransactionAsync(target, "accounting:platform");
                await DatabaseFactory.LockTransactionAsync(target, NotesRepository.WriteLock);
                await DatabaseFactory.LockTransactionAsync(target, "personal-couple-v1");
                await DatabaseFactory.LockTransactionAsync(target, "personal:dictionary");
                await DatabaseFactory.LockTransactionAsync(target, "platform:dictionary");
                foreach (var table in Tables) if (source.DbMaintenance.IsAnyTable(table, false)) await source.Ado.ExecuteCommandAsync("LOCK TABLE \"" + table + "\" IN SHARE MODE");
                if (source.DbMaintenance.IsAnyTable("sys_dictionary", false)) await source.Ado.ExecuteCommandAsync("LOCK TABLE sys_dictionary IN SHARE MODE");
                if (source.DbMaintenance.IsAnyTable("sys_dictionary_type", false)) await source.Ado.ExecuteCommandAsync("LOCK TABLE sys_dictionary_type IN SHARE MODE");
                await Copy<PersonalAccount>(source, target, organization.DatabaseName, organization.Id);
                await Copy<AccountingCategory>(source, target, organization.DatabaseName, organization.Id);
                await Copy<AccountingEntry>(source, target, organization.DatabaseName, organization.Id);
                await Copy<AccountingAttachment>(source, target, organization.DatabaseName, organization.Id);
                await Copy<AccountingCurrency>(source, target, organization.DatabaseName, organization.Id);
                await Copy<AccountingTemplate>(source, target, organization.DatabaseName, organization.Id);
                await Copy<AccountingBudget>(source, target, organization.DatabaseName, organization.Id);
                await Copy<AccountingProfile>(source, target, organization.DatabaseName, organization.Id);
                await Copy<PersonalNotebook>(source, target, organization.DatabaseName, organization.Id);
                await Copy<PersonalNote>(source, target, organization.DatabaseName, organization.Id);
                await Copy<PersonalNoteHistory>(source, target, organization.DatabaseName, organization.Id);
                await Copy<NoteAttachment>(source, target, organization.DatabaseName, organization.Id);
                foreach (var type in MigratedTypes.Where(type => type.Namespace == "API.Domains.Personal.Couple.Entities"))
                {
                    var task = (Task)typeof(AccountingMigrationRepository).GetMethod(nameof(Copy), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                        .MakeGenericMethod(type).Invoke(this, [source, target, organization.DatabaseName, organization.Id])!;
                    await task;
                }
                await CopyDictionaries(source, target, organization.DatabaseName, organization.Id);
                await CheckRelations(target);
                var fileCheck = await CheckFilesAsync(target, organization.Id);
                var recordedFiles = await target.Queryable<AccountingMigration>().Where(x => x.SourceDatabase == organization.DatabaseName && x.FileManifestDigest != "").Select(x => x.FileManifestDigest).ToListAsync();
                if (recordedFiles.Any(x => x != fileCheck.ManifestDigest)) throw new BusinessException("历史附件摘要已变化，请人工核对", HttpStatusCode.Conflict);
                await target.Updateable<AccountingMigration>().SetColumns(x => x.FileManifestDigest == fileCheck.ManifestDigest).Where(x => x.SourceDatabase == organization.DatabaseName && x.FileManifestDigest == "").ExecuteCommandAsync();
                await target.Ado.CommitTranAsync();
                await source.Ado.RollbackTranAsync(); // 来源只读 保留原表和文件作为恢复依据
            }
            catch { await target.Ado.RollbackTranAsync(); await source.Ado.RollbackTranAsync(); throw; }
        }
        if (migrate)
        {
            await target.Ado.BeginTranAsync();
            try
            {
                await DatabaseFactory.LockTransactionAsync(target, "personal-couple-v1");
                await UpgradeSharedContentAsync(target);
                await target.Ado.CommitTranAsync();
            }
            catch { await target.Ado.RollbackTranAsync(); throw; }
        }
    }
    private static string[] Tables => TableNames(MigratedTypes);
    private static string[] TableNames(IEnumerable<Type> types) => types.Select(type => type.GetCustomAttributes(typeof(SugarTable), false).Cast<SugarTable>().Single().TableName).ToArray();
    private async Task Copy<T>(SqlSugarClient source, SqlSugarClient target, string database, long sourceOrganization) where T : BaseEntity, new()
    {
        var table = typeof(T).GetCustomAttributes(typeof(SugarTable), false).Cast<SugarTable>().Single().TableName;
        var receipt = await target.Queryable<AccountingMigration>().Where(x => x.SourceDatabase == database && x.SourceTable == table).FirstAsync();
        var rows = await ReadSourceRows<T>(source);
        var digest = Digest(rows);
        var snapshot = JsonSerializer.Serialize(rows);
        var sourceCount = rows.Count;
        foreach (var row in rows)
            if (row.CreatedByUserId is not long owner || !await target.Queryable<User>().Where(x => x.Id == owner).AnyAsync())
                throw new BusinessException("历史数据缺少有效账号归属，请核对后迁移", HttpStatusCode.Conflict);
        // 未选择的默认配置完整保存在来源及迁移快照中 不伪装成当前账号的生效配置
        rows = rows.Where(row => SelectedDefault(row, database)).ToList();
        foreach (var row in rows)
        {
            if (row.OrganizationId != null && row.OrganizationId != sourceOrganization) throw new BusinessException("历史数据来源组织与记录归属不一致，请核对后迁移", HttpStatusCode.Conflict);
            row.OrganizationId = sourceOrganization;
        }
        foreach (var entry in rows.OfType<AccountingEntry>().Where(x => x.Currency == "CNY" && x.BaseAmount == 0 && x.Amount > 0)) entry.BaseAmount = entry.Amount;
        var targetDigest = Digest(rows);
        if (receipt != null)
        {
            if (receipt.SourceCount != sourceCount || receipt.SourceDigest != digest)
                throw new BusinessException("历史迁移来源已变化，请核对后迁移", HttpStatusCode.Conflict);
            if ((typeof(T) == typeof(AccountingProfile) || typeof(T) == typeof(AccountingCurrency)) && receipt.TargetDigest.Length == 0 && rows.Count != sourceCount)
                throw new BusinessException("迁移默认配置选择已变化，请人工核对既有收据", HttpStatusCode.Conflict);
            if ((typeof(T) == typeof(AccountingProfile) || typeof(T) == typeof(AccountingCurrency)) && receipt.TargetDigest.Length > 0
                && !(JsonSerializer.Deserialize<long[]>(receipt.TargetIdsJson) ?? []).Order().SequenceEqual(rows.Select(x => x.Id).Order()))
                throw new BusinessException("迁移默认配置选择已变化，请人工核对既有收据", HttpStatusCode.Conflict);
            if (receipt.State == "restored")
            {
                var restored = await TargetRows<T>(target, receipt);
                if (!MatchesTargetSnapshot(restored, receipt)) throw new BusinessException("迁移目标已变化，不能恢复或覆盖", HttpStatusCode.Conflict);
                var replay = JsonSerializer.Deserialize<T[]>(receipt.TargetSnapshotJson) ?? [];
                if (replay.Length != (receipt.TargetCount >= 0 ? receipt.TargetCount : receipt.SourceCount)) throw new BusinessException("迁移收据缺少关联清单，请先核对", HttpStatusCode.Conflict);
                foreach (var row in replay) await target.Updateable(row).Where(x => x.Id == row.Id).ExecuteCommandAsync();
                receipt.State = "copied"; receipt.TargetDigest = Digest(replay.OrderBy(x => x.Id));
                await target.Updateable(receipt).ExecuteCommandAsync();
            }
            else if (receipt.State != "copied") throw new BusinessException("迁移状态无效", HttpStatusCode.Conflict);
            else if (receipt.TargetDigest.Length == 0)
            {
                receipt.TargetIdsJson = JsonSerializer.Serialize(rows.Select(x => x.Id).ToArray());
                receipt.TargetCount = rows.Count;
                if (Digest(await TargetRows<T>(target, receipt)) != targetDigest) throw new BusinessException("迁移目标已变化，不能恢复或覆盖", HttpStatusCode.Conflict);
                receipt.TargetDigest = targetDigest; receipt.SourceSnapshotJson = snapshot; receipt.TargetSnapshotJson = JsonSerializer.Serialize(rows); receipt.TargetCount = rows.Count; await target.Updateable(receipt).ExecuteCommandAsync();
            }
            return;
        }
        foreach (var row in rows)
        {
            if (row.CreatedByUserId is not long owner || !await target.Queryable<User>().Where(x => x.Id == owner).AnyAsync())
                throw new BusinessException("历史数据缺少有效账号归属，请核对后迁移", HttpStatusCode.Conflict);
            if (await target.Queryable<T>().Where(x => x.Id == row.Id).AnyAsync()) throw new BusinessException("记账迁移存在主键冲突，请人工核对来源，不自动覆盖");
            if (row is API.Domains.Personal.Couple.Entities.CoupleRelationship pair && pair.Status == "active" && !pair.IsDeleted
                && await target.Queryable<API.Domains.Personal.Couple.Entities.CoupleRelationship>().Where(x => !x.IsDeleted && x.Status == "active" && (x.FirstUserId == pair.FirstUserId || x.SecondUserId == pair.FirstUserId || x.FirstUserId == pair.SecondUserId || x.SecondUserId == pair.SecondUserId)).AnyAsync())
                throw new BusinessException("同一账号来自多个组织的有效共享关系冲突，请人工选择", HttpStatusCode.Conflict);
            if (row is API.Domains.Personal.Couple.Entities.CoupleRecord record && record.ClientRequestId.Length > 0
                && await target.Queryable<API.Domains.Personal.Couple.Entities.CoupleRecord>().Where(x => x.CreatedByUserId == record.CreatedByUserId && x.ClientRequestId == record.ClientRequestId).AnyAsync())
                throw new BusinessException("共享历史存在重复请求标识，请人工核对", HttpStatusCode.Conflict);
            if (typeof(T) == typeof(AccountingProfile) && await target.Queryable<T>().Where(x => x.CreatedByUserId == row.CreatedByUserId).AnyAsync()) throw new BusinessException("记账个人默认配置来自多个组织，请先明确合并规则");
            if (row is AccountingEntry entry && await target.Queryable<AccountingEntry>().Where(x => x.CreatedByUserId == entry.CreatedByUserId && x.ClientRequestId == entry.ClientRequestId).AnyAsync()) throw new BusinessException("来源账本有重复请求标识，请核对后迁移");
            if (row is AccountingCurrency currency && await target.Queryable<AccountingCurrency>().Where(x => x.CreatedByUserId == currency.CreatedByUserId && x.Code == currency.Code).AnyAsync()) throw new BusinessException("同一账号的币种配置来自多个组织，请先明确合并规则");
            await target.Insertable(row).ExecuteCommandAsync();
        }
        await target.Insertable(new AccountingMigration { SourceDatabase = database, SourceTable = table, SourceCount = sourceCount,
            SourceDigest = digest, TargetDigest = targetDigest, SourceSnapshotJson = snapshot, TargetSnapshotJson = JsonSerializer.Serialize(rows), TargetCount = rows.Count, TargetIdsJson = JsonSerializer.Serialize(rows.Select(x => x.Id).ToArray()) }).ExecuteCommandAsync();
    }
    // PostgreSQL 固定小数位会把 5.00 回读为 5.00000000 核对快照完整性后按 JSON 数值比较 不能把精度表示差异当成金额变化
    private static bool MatchesTargetSnapshot<T>(IEnumerable<T> rows, AccountingMigration receipt)
    {
        if (Digest(rows) == receipt.TargetDigest) return true;
        var snapshot = receipt.TargetSnapshotJson;
        if (string.IsNullOrWhiteSpace(snapshot) || Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot))) != receipt.TargetDigest) return false;
        using var expected = JsonDocument.Parse(snapshot);
        return JsonElement.DeepEquals(expected.RootElement, JsonSerializer.SerializeToElement(rows));
    }
    private static string Digest<T>(IEnumerable<T> rows) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(rows))));

    private static async Task CheckRelations(SqlSugarClient db)
    {
        if (await db.Queryable<PersonalNote>().Where(x => x.NotebookId != null && !SqlFunc.Subqueryable<PersonalNotebook>().Where(b => b.Id == x.NotebookId && (b.CreatedByUserId == x.CreatedByUserId || b.IsShared && SqlFunc.Subqueryable<NoteBookMember>().Where(m => m.NotebookId == b.Id && m.UserId == x.CreatedByUserId).Any())).Any()).AnyAsync()
            || await db.Queryable<NoteAttachment>().Where(x => !SqlFunc.Subqueryable<PersonalNote>().Where(n => n.Id == x.NoteId && (n.CreatedByUserId == x.CreatedByUserId || SqlFunc.Subqueryable<NoteBookMember>().Where(m => m.NotebookId == n.NotebookId && m.UserId == x.CreatedByUserId).Any() || SqlFunc.Subqueryable<PersonalNotebook>().Where(b => b.Id == n.NotebookId && b.IsShared && b.CreatedByUserId == x.CreatedByUserId).Any())).Any()).AnyAsync()
            || await db.Queryable<PersonalNoteHistory>().Where(x => !SqlFunc.Subqueryable<PersonalNote>().Where(n => n.Id == x.NoteId && (n.CreatedByUserId == x.CreatedByUserId || SqlFunc.Subqueryable<NoteBookMember>().Where(m => m.NotebookId == n.NotebookId && m.UserId == x.CreatedByUserId).Any() || SqlFunc.Subqueryable<PersonalNotebook>().Where(b => b.Id == n.NotebookId && b.IsShared && b.CreatedByUserId == x.CreatedByUserId).Any())).Any()).AnyAsync()
            || await db.Queryable<AccountingEntry>().Where(x => !SqlFunc.Subqueryable<PersonalAccount>().Where(a => a.Id == x.AccountId && ((x.IsDeleted || x.Kind == "transfer" && x.SharedSpaceId == null) && a.CreatedByUserId == x.CreatedByUserId || x.SharedSpaceId == null && a.SharedSpaceId == null && a.CreatedByUserId == x.CreatedByUserId || x.SharedSpaceId != null && a.SharedSpaceId == x.SharedSpaceId && SqlFunc.Subqueryable<AccountingLedgerMember>().Where(m => m.SpaceId == x.SharedSpaceId && m.UserId == x.CreatedByUserId && !m.IsDeleted).Any())).Any()).AnyAsync()
            || await db.Queryable<AccountingEntry>().Where(x => x.ToAccountId != null && !SqlFunc.Subqueryable<PersonalAccount>().Where(a => a.Id == x.ToAccountId && ((x.IsDeleted || x.Kind == "transfer" && x.SharedSpaceId == null) && a.CreatedByUserId == x.CreatedByUserId || (a.SharedSpaceId == x.SharedSpaceId || a.SharedSpaceId == null && x.SharedSpaceId == null) && (a.CreatedByUserId == x.CreatedByUserId || x.SharedSpaceId != null))).Any()).AnyAsync()
            || await db.Queryable<AccountingEntry>().Where(x => x.CategoryId != null && !SqlFunc.Subqueryable<AccountingCategory>()
                .Where(c => c.Id == x.CategoryId && c.Kind == x.Kind
                    && (c.SharedSpaceId != null && c.SharedSpaceId == x.SharedSpaceId
                        || c.SharedSpaceId == null && (c.CreatedByUserId == x.CreatedByUserId
                            || SqlFunc.Subqueryable<AccountingLedgerSpace>().Where(s => s.Id == x.SharedSpaceId
                                && (s.OwnerUserId == c.CreatedByUserId || SqlFunc.Subqueryable<AccountingLedgerMember>()
                                    .Where(m => m.SpaceId == s.Id && m.UserId == c.CreatedByUserId).Any())).Any()))).Any()).AnyAsync()
            || await db.Queryable<AccountingCategory>().Where(x => x.ParentId != null && !SqlFunc.Subqueryable<AccountingCategory>().Where(p => p.Id == x.ParentId && p.Kind == x.Kind && (p.SharedSpaceId == x.SharedSpaceId || p.SharedSpaceId == null && x.SharedSpaceId == null) && (p.SharedSpaceId != null || p.CreatedByUserId == x.CreatedByUserId)).Any()).AnyAsync()
            || await db.Queryable<AccountingAttachment>().Where(x => !SqlFunc.Subqueryable<AccountingEntry>().Where(e => e.Id == x.EntryId && (e.CreatedByUserId == x.CreatedByUserId || e.SharedSpaceId != null && SqlFunc.Subqueryable<AccountingLedgerMember>().Where(m => m.SpaceId == e.SharedSpaceId && m.UserId == x.CreatedByUserId && !m.IsDeleted && (m.Status == "active" || m.Status == "ended" || m.Status == "removed")).Any())).Any()).AnyAsync())
            throw new BusinessException("历史数据关联不完整或账号归属冲突，请核对后迁移", HttpStatusCode.Conflict);
        await CheckSharedRelations(db);
        await CheckTemplateRelations(db);
    }
    private async Task CopyDictionaries(SqlSugarClient source, SqlSugarClient target, string database, long organization)
    {
        const string table = "personal_dictionary";
        var receipt = await target.Queryable<AccountingMigration>().Where(x => x.SourceDatabase == database && x.SourceTable == table).FirstAsync();
        var allItems = await ReadSourceRows<API.Domains.Configuration.Entities.DictionaryItem>(source);
        var sourceTypes = await ReadSourceRows<API.Domains.Configuration.Entities.DictionaryType>(source);
        var sourceDigest = DictionarySourceDigest(allItems, sourceTypes);
        var items = allItems.Where(x => x.Type == "note_label" || x.Type.StartsWith("couple_", StringComparison.Ordinal)).ToList();
        foreach (var item in allItems.Where(x => API.Domains.Configuration.Repositories.InfrastructureRepository.IsPlatformDictionary(x.Type) && !x.Type.StartsWith("couple_", StringComparison.Ordinal) && !x.IsDeleted))
        {
            var platform = await target.Queryable<API.Domains.Configuration.Entities.DictionaryItem>().Where(x => x.OrganizationId == 0 && x.Type == item.Type && x.Code == item.Code && !x.IsDeleted).FirstAsync();
            if (platform != null && platform.Name == item.Name && platform.Enabled == item.Enabled && platform.Sort == item.Sort) continue;
            // 只接受人工明确选择保留平台值 原组织值完整存入快照 不自动覆盖系统字典
            if (configuration[$"PersonalData:SystemDictionarySelections:{item.Type}:{item.Code}"] != "platform")
                throw new BusinessException("系统字典来源冲突，请人工选择平台值并保留来源快照", HttpStatusCode.Conflict);
        }
        if (receipt != null)
        {
            if (receipt.SourceDigest != sourceDigest) throw new BusinessException("历史迁移来源已变化，请核对后迁移", HttpStatusCode.Conflict);
            if (receipt.State == "restored")
            {
                var rows = await TargetRows<PersonalDictionaryItem>(target, receipt);
                if (rows.Count != receipt.TargetCount || Digest(rows) != receipt.TargetDigest) throw new BusinessException("迁移目标已变化，不能恢复或覆盖", HttpStatusCode.Conflict);
                foreach (var row in rows)
                { row.IsDeleted = items.Single(x => x.Id == row.SourceItemId).IsDeleted; await target.Updateable(row).Where(x => x.Id == row.Id).ExecuteCommandAsync(); }
                receipt.State = "copied"; receipt.TargetDigest = Digest(rows); await target.Updateable(receipt).ExecuteCommandAsync();
            }
            else if (receipt.State != "copied") throw new BusinessException("迁移状态无效", HttpStatusCode.Conflict);
            return;
        }
        var copies = new List<PersonalDictionaryItem>();
        var owners = (await target.Queryable<PersonalNote>().Where(x => x.OrganizationId == organization).Select(x => x.CreatedByUserId).ToListAsync())
            .Concat(await target.Queryable<PersonalNoteHistory>().Where(x => x.OrganizationId == organization).Select(x => x.CreatedByUserId).ToListAsync()).Where(x => x != null).Select(x => x!.Value).Distinct().ToArray();
        var pairs = await target.Queryable<API.Domains.Personal.Couple.Entities.CoupleRelationship>().Where(x => x.OrganizationId == organization).Select(x => x.Id).ToListAsync();
        foreach (var item in items)
        foreach (var owner in item.Type == "note_label" ? owners : pairs.ToArray())
        {
            var scope = item.Type == "note_label" ? "account" : "space";
            if (await target.Queryable<PersonalDictionaryItem>().Where(x => x.Scope == scope && x.OwnerId == owner && x.Type == item.Type && x.Code == item.Code).AnyAsync())
                throw new BusinessException("不同来源的个人或空间分类编码冲突，请人工选择映射", HttpStatusCode.Conflict);
            copies.Add(new PersonalDictionaryItem { Scope = scope, OwnerId = owner, Type = item.Type, Code = item.Code, Name = item.Name,
                Enabled = item.Enabled && sourceTypes.Any(t=>t.Code==item.Type && !t.IsDeleted && t.Enabled), Sort = item.Sort, IsDeleted = item.IsDeleted, CreatedAt = item.CreatedAt, UpdatedAt = item.UpdatedAt,
                CreatedByUserId = item.CreatedByUserId, UpdateByUserId = item.UpdateByUserId, OrganizationId = organization, SourceDatabase = database, SourceItemId = item.Id });
        }
        if (copies.Count > 0) await target.Insertable(copies).ExecuteCommandAsync();
        await target.Insertable(new AccountingMigration { SourceDatabase = database, SourceTable = table, SourceCount = items.Count,
            SourceDigest = sourceDigest, SourceSnapshotJson = JsonSerializer.Serialize(new { Items=allItems, Types=sourceTypes }), TargetDigest = Digest(copies.OrderBy(x => x.Id)), TargetSnapshotJson = JsonSerializer.Serialize(copies.OrderBy(x => x.Id)), TargetCount = copies.Count, TargetIdsJson = JsonSerializer.Serialize(copies.Select(x => x.Id).ToArray()) }).ExecuteCommandAsync();
    }
    private static string DictionarySourceDigest(List<API.Domains.Configuration.Entities.DictionaryItem> items,List<API.Domains.Configuration.Entities.DictionaryType> types)
    {
        bool Related(string code)=>code=="note_label"||API.Domains.Configuration.Repositories.InfrastructureRepository.IsPlatformDictionary(code);
        return Digest(new[]{new { Items=items.Where(x=>Related(x.Type)).OrderBy(x=>x.Id).ToArray(),Types=types.Where(x=>Related(x.Code)).OrderBy(x=>x.Id).ToArray() }});
    }
}
