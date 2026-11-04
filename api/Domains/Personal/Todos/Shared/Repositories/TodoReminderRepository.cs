using static API.Domains.Personal.Repositories.AccountFeatureRepository;
using API.Infrastructure;
using API.Domains.Personal.Todos.Entities;
using API.Domains.SystemManagement.Entities;
namespace API.Domains.Personal.Todos.Repositories;
/// <summary>站内个人提醒即持久化投递目标 提交后才进入本人收件箱 不依赖组织通知</summary>
public sealed class TodoReminderRepository(DatabaseFactory factory, IConfiguration configuration, ILogger<TodoReminderRepository> logger)
{
    /// <summary>待办提醒：投递到期提醒并更新重试状态。</summary>
    /// <param name="token">取消令牌。</param>
    public async Task Dispatch(CancellationToken token)
    {
        if (configuration.GetValue("PersonalData:Maintenance", false)) return;
        using var db = factory.Create(factory.CatalogName);
        var now = DateTime.UtcNow;
        var pending = await db.Queryable<TodoReminder>().Where(x => !x.IsDeleted && x.State == "pending" && x.NextAttemptAt <= now).OrderBy(x => x.NextAttemptAt).Take(200).ToListAsync();
        foreach (var candidate in pending)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                await db.Ado.BeginTranAsync();
                await DatabaseFactory.LockTransactionAsync(db, "todos-owner:" + candidate.OwnerUserId);
                var delivery = await db.Queryable<TodoReminder>().Where(x => x.Id == candidate.Id && x.State == "pending" && x.NextAttemptAt <= now).FirstAsync();
                if (delivery != null)
                {
                    var task = await db.Queryable<TodoTask>().Where(x => x.Id == delivery.TaskId && x.OwnerUserId == delivery.OwnerUserId).FirstAsync();
                    var enabled = await db.Queryable<User>().Where(x => x.Id == delivery.OwnerUserId && !x.IsDeleted && x.Enabled).AnyAsync();
                    if (task == null || task.IsDeleted || task.Archived || task.Status != "open" || task.Version != delivery.TaskVersion || task.RemindAt == null)
                        delivery.State = "cancelled";
                    else if (enabled) { delivery.State = "delivered"; delivery.DeliveredAt = now; }
                    else delivery.NextAttemptAt = now.AddMinutes(10);
                    Utc(delivery); delivery.Attempts++; delivery.UpdatedAt = now;
                    await db.Updateable(delivery).ExecuteCommandAsync();
                }
                await db.Ado.CommitTranAsync();
            }
            catch (Exception error)
            {
                await db.Ado.RollbackTranAsync();
                // 下次 Quartz 扫描会重试 失败诊断只含投递 ID 不记录待办正文
                logger.LogWarning(error, "个人提醒投递失败 DeliveryId={DeliveryId}", candidate.Id);
                await db.Updateable<TodoReminder>().SetColumns(x => new TodoReminder { NextAttemptAt = DateTime.UtcNow.AddMinutes(1), Attempts = x.Attempts + 1 })
                    .Where(x => x.Id == candidate.Id && x.State == "pending").ExecuteCommandAsync();
            }
        }
    }
}
