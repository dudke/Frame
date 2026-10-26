using API.Authentication.Entities;
using API.Infrastructure;
using API.Tools.Common;
namespace API.Authentication.Repositories;
/// <summary>
/// 独立主库事务保存验证码 防止业务回滚撤销失败计数或重复消费
/// </summary>
/// <param name="factory">主库连接工厂</param>
public sealed class EmailVerificationRepository(DatabaseFactory factory)
{
    /// <summary>
    /// 串行发送同一邮箱用途 旧验证码失效
    /// </summary>
    /// <param name="row">验证码记录</param>
    /// <param name="cooldown">重发间隔秒数</param>
    /// <returns>发送记录任务</returns>
    public async Task IssueAsync(EmailChallenge row, int cooldown)
    {
        using var db = factory.Create(factory.CatalogName);
        await db.Ado.BeginTranAsync();
        try
        {
            await db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(hashtext(@key))", new { key = "email-code:" + row.CreatedByUserId });
            var last = await db.Queryable<EmailChallenge>().Where(x => x.Purpose == row.Purpose && x.CreatedByUserId == row.CreatedByUserId && !x.IsDeleted)
                .OrderByDescending(x => x.CreatedAt).FirstAsync();
            if (last is not null && UtcTime.FromDatabase(last.CreatedAt).AddSeconds(cooldown) > DateTime.UtcNow) throw new BusinessException("验证码发送过于频繁 请稍后重试");
            await db.Updateable<EmailChallenge>().SetColumns(x => new EmailChallenge { ConsumedAt = DateTime.UtcNow })
                .Where(x => x.Email == row.Email && x.Purpose == row.Purpose && x.CreatedByUserId == row.CreatedByUserId && x.ConsumedAt == null).ExecuteCommandAsync();
            await db.Insertable(row).ExecuteCommandAsync();
            await db.Ado.CommitTranAsync();
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }
    /// <summary>
    /// 原子消费验证码 错误次数独立提交
    /// </summary>
    /// <param name="id">请求标识</param>
    /// <param name="email">邮箱</param>
    /// <param name="purpose">业务用途</param>
    /// <param name="actor">操作账号 匿名为空</param>
    /// <param name="hash">待比较摘要</param>
    /// <param name="maxAttempts">最多失败次数</param>
    /// <returns>是否成功消费</returns>
    public async Task<bool> ConsumeAsync(long id, string email, string purpose, long? actor, string hash, int maxAttempts)
    {
        using var db = factory.Create(factory.CatalogName);
        await db.Ado.BeginTranAsync();
        try
        {
            await db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(@id)", new { id });
            var row = await db.Queryable<EmailChallenge>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
            var valid = row is not null && row.Email == email && row.Purpose == purpose && row.CreatedByUserId == actor
                && row.ConsumedAt == null && UtcTime.FromDatabase(row.ExpiresAt) > DateTime.UtcNow && row.Attempts < maxAttempts;
            var match = valid && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(row!.CodeHash), System.Text.Encoding.UTF8.GetBytes(hash));
            if (valid)
                await db.Updateable<EmailChallenge>().SetColumns(x => new EmailChallenge { Attempts = row!.Attempts + (match ? 0 : 1), ConsumedAt = match ? DateTime.UtcNow : null })
                    .Where(x => x.Id == id).ExecuteCommandAsync();
            await db.Ado.CommitTranAsync();
            return match;
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }
}
