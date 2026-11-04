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

/// <summary>三个账号模块共用平台事务 持久化幂等及无正文审计</summary>
public sealed class AccountFeatureRepository(DatabaseConnections connections, DatabaseUnitOfWork unit, CurrentUser current)
{
    /// <summary>数据库客户端。</summary>
    public SqlSugarClient Db => connections.Catalog;
    /// <summary>当前操作者。</summary>
    public long Actor => current.Id;
    /// <summary>个人功能数据：创建仅包含本人记录的查询。</summary>
    /// <returns>操作结果。</returns>
    public ISugarQueryable<T> Own<T>() where T : AccountFeatureEntity, new()
        => Db.Queryable<T>().Where(x => x.OwnerUserId == Actor && !x.IsDeleted);
    /// <summary>个人功能数据：读取详情。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<T> Get<T>(long id) where T : AccountFeatureEntity, new()
        => Utc(await Own<T>().Where(x => x.Id == id).FirstAsync()) ?? throw new BusinessException("记录不存在或无权访问", HttpStatusCode.NotFound);
    /// <summary>个人功能数据：将记录时间规范为 UTC。</summary>
    /// <param name="row">数据记录。</param>
    /// <returns>操作结果。</returns>
    public static T? Utc<T>(T? row) where T : BaseEntity, new() => BaseRepository<T>.NormalizeUtc(row);
    /// <summary>个人功能数据：将记录时间规范为 UTC。</summary>
    /// <param name="rows">数据记录列表。</param>
    /// <returns>操作结果。</returns>
    public static List<T> Utc<T>(List<T> rows) where T : BaseEntity, new() { foreach (var row in rows) Utc(row); return rows; }
    /// <summary>校验记录并发版本，不匹配时拒绝写入。</summary>
    /// <param name="row">数据记录。</param>
    /// <param name="version">并发版本号。</param>
    public static void Check(AccountFeatureEntity row, int version)
    { if (row.Version != version) throw new BusinessException("记录已更新，请刷新后重试", HttpStatusCode.Conflict); }
    /// <summary>个人功能数据：保存数据。</summary>
    /// <param name="row">数据记录。</param>
    public async Task Save<T>(T row) where T : BaseEntity, new()
    {
        Utc(row);
        row.UpdatedAt = DateTime.UtcNow; row.UpdateByUserId = Actor; row.OrganizationId = null;
        if (row is AccountFeatureEntity owned) owned.Version++;
        await Db.Updateable(row).ExecuteCommandAsync();
    }
    /// <summary>个人功能数据：插入新记录。</summary>
    /// <param name="row">数据记录。</param>
    public async Task Insert<T>(T row) where T : BaseEntity, new()
    { row.CreatedByUserId = Actor; row.OrganizationId = null; await Db.Insertable(row).ExecuteCommandAsync(); }
    /// <summary>个人功能数据：在事务中执行指定业务操作。</summary>
    /// <param name="key">事务业务锁键。</param>
    /// <param name="action">事务中执行的业务委托。</param>
    /// <returns>操作结果。</returns>
    public Task<T> Transaction<T>(string key, Func<Task<T>> action) => unit.ExecuteAsync(action, key, catalog: true);
    /// <summary>个人功能数据：幂等执行写入操作。</summary>
    /// <param name="requestId">幂等请求标识。</param>
    /// <param name="action">操作类型。</param>
    /// <param name="input">请求数据。</param>
    /// <param name="write">写入操作委托。</param>
    /// <returns>操作结果。</returns>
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
    /// <summary>个人功能数据：分页查询。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    public static void Page(int page, int size)
    { if (page < 1 || size < 1 || size > 100 || (long)page * size > int.MaxValue) throw new BusinessException("分页参数无效"); }
    /// <summary>个人功能数据：校验并规范化文本。</summary>
    /// <param name="value">待处理值。</param>
    /// <param name="max">允许的最大长度。</param>
    /// <param name="required">是否必填。</param>
    /// <returns>操作结果。</returns>
    public static string Text(string? value, int max, bool required = false)
    { var text = (value ?? "").Trim(); if (text.Length > max || required && text.Length == 0) throw new BusinessException("文本长度无效"); return text; }
}
