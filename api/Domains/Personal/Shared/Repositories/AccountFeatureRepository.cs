using API.Authentication.Services;
using API.Common.Entities;
using API.Common.Repositories;
using API.Domains.Personal.Entities;
using API.Domains.Logs.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace API.Domains.Personal.Repositories;

/// <summary>三个账号模块共用平台事务、持久化幂等及无正文审计。</summary>
public sealed class AccountFeatureRepository(DatabaseConnections connections, DatabaseUnitOfWork unit, CurrentUser current)
{
    public SqlSugarClient Db => connections.Catalog;
    public long Actor => current.Id;
    public ISugarQueryable<T> Own<T>() where T : AccountFeatureEntity, new()
        => Db.Queryable<T>().Where(x => x.OwnerUserId == Actor && !x.IsDeleted);
    public async Task<T> Get<T>(long id) where T : AccountFeatureEntity, new()
        => Utc(await Own<T>().Where(x => x.Id == id).FirstAsync()) ?? throw new BusinessException("记录不存在或无权访问", HttpStatusCode.NotFound);
    public static T? Utc<T>(T? row) where T : BaseEntity, new() => BaseRepository<T>.NormalizeUtc(row);
    public static List<T> Utc<T>(List<T> rows) where T : BaseEntity, new() { foreach (var row in rows) Utc(row); return rows; }
    public static void Check(AccountFeatureEntity row, int version)
    { if (row.Version != version) throw new BusinessException("记录已更新，请刷新后重试", HttpStatusCode.Conflict); }
    public async Task Save<T>(T row) where T : BaseEntity, new()
    {
        Utc(row);
        row.UpdatedAt = DateTime.UtcNow; row.UpdateByUserId = Actor; row.OrganizationId = null;
        if (row is AccountFeatureEntity owned) owned.Version++;
        await Db.Updateable(row).ExecuteCommandAsync();
    }
    public async Task Insert<T>(T row) where T : BaseEntity, new()
    { row.CreatedByUserId = Actor; row.OrganizationId = null; await Db.Insertable(row).ExecuteCommandAsync(); }
    public Task<T> Transaction<T>(string key, Func<Task<T>> action) => unit.ExecuteAsync(action, key, catalog: true);
    public async Task<long> Command(string requestId, string action, object input, Func<Task<long>> write)
    {
        if (!Guid.TryParse(requestId, out var request)) throw new BusinessException("提交标识无效");
        var key = request.ToString("N");
        await unit.LockAsync("account-command:" + Actor + ":" + key);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(input))));
        var previous = await Db.Queryable<PersonalCommand>().Where(x => x.OwnerUserId == Actor && x.RequestId == key).FirstAsync();
        if (previous != null)
        {
            if (previous.Action != action || previous.Fingerprint != hash) throw new BusinessException("提交标识已用于其他操作", HttpStatusCode.Conflict);
            return previous.TargetId;
        }
        var target = await write();
        await Insert(new PersonalCommand { OwnerUserId = Actor, RequestId = key, Action = action, Fingerprint = hash, TargetId = target });
        await Insert(new BusinessAuditLog { Module = action.Split(':')[0], Action = action, Target = target.ToString(), UserName = Actor.ToString() });
        return target;
    }
    public static void Page(int page, int size)
    { if (page < 1 || size < 1 || size > 100 || (long)page * size > int.MaxValue) throw new BusinessException("分页参数无效"); }
    public static string Text(string? value, int max, bool required = false)
    { var text = (value ?? "").Trim(); if (text.Length > max || required && text.Length == 0) throw new BusinessException("文本长度无效"); return text; }
}
