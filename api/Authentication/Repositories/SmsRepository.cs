using API.Authentication.Entities;
using API.Infrastructure;
namespace API.Authentication.Repositories;
/// <summary>
/// 主库短信记录按业务键幂等保存 仅接收已加密正文
/// </summary>
/// <param name="factory">主库连接</param>
public sealed class SmsRepository(DatabaseFactory factory)
{
    /// <summary>
    /// 保存模拟发送结果 不向调用方回传正文
    /// </summary>
    /// <param name="phone">目标号码</param>
    /// <param name="content">密文</param>
    /// <param name="eventKey">业务幂等键</param>
    /// <returns>发送状态</returns>
    public async Task<string> SaveAsync(string phone, string content, string eventKey)
    {
        using var db = factory.Create(factory.CatalogName);
        await db.Ado.BeginTranAsync();
        try
        {
            await db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(hashtext(@key))", new { key = "sms:" + eventKey });
            var old = await db.Queryable<SmsDispatch>().Where(x => x.EventKey == eventKey && !x.IsDeleted).FirstAsync();
            if (old is not null) { await db.Ado.CommitTranAsync(); return old.Status; }
            await db.Insertable(new SmsDispatch { EventKey = eventKey, Phone = phone, Status = "simulated", ProtectedContent = content }).ExecuteCommandAsync();
            await db.Ado.CommitTranAsync();
            return "simulated";
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }
}
