// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/home
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
// 页面路由 /personal/couple/reminders
using API.Domains.Configuration.Entities;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.Personal.Couple.Entities;
using API.Domains.Personal.Couple.Services;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using SqlSugar;
using API.Domains.Personal.Couple.Dtos;
using System.Text.Json;

namespace API.Domains.Personal.Couple.Repositories;

/// <summary>
/// 后台提醒 每次扫描源记录 不生成会过期的未来消息队列
/// </summary>
/// <param name="factory">连接工厂</param>
public sealed class CoupleReminderRepository(DatabaseFactory factory)
{
    /// <summary>
    /// 同步检查账号 成员及菜单读取授权
    /// </summary>
    /// <param name="catalog">主库</param>
    /// <param name="tenant">组织库</param>
    /// <param name="org">组织</param>
    /// <param name="userId">账号</param>
    /// <returns>可接收</returns>
    private static async Task<bool> Allowed(SqlSugarClient catalog, SqlSugarClient tenant, long org, long userId)
    {
        var user = await catalog.Queryable<User>().Where(x => !x.IsDeleted && x.Enabled && x.Id == userId).FirstAsync();
        if (user is null) return false;
        if (!user.IsAdministrator && !await catalog.Queryable<OrganizationMember>().Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == org && x.UserId == userId).AnyAsync()) return false;
        if (user.IsAdministrator) return true;
        var roles = await tenant.Queryable<Role>().Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == org && SqlFunc.Subqueryable<UserRole>()
            .Where(r => !r.IsDeleted && r.OrganizationId == org && r.UserId == userId && r.RoleId == x.Id).Any()).Select(x => x.Id).ToListAsync();
        return roles.Count > 0 && await tenant.Queryable<Menu>().Where(x => !x.IsDeleted && x.Enabled && x.OrganizationId == org && x.PermissionCode == "couple:read"
            && SqlFunc.Subqueryable<RoleMenu>().Where(r => !r.IsDeleted && r.OrganizationId == org && roles.Contains(r.RoleId) && r.MenuId == x.Id).Any()).AnyAsync();
    }
    /// <summary>
    /// 一分钟轮询 当日本地时间到达后补发 当日之前错过的提醒不追溯
    /// </summary>
    /// <param name="token">取消</param>
    /// <returns>完成</returns>
    public async Task Dispatch(CancellationToken token)
    {
        using var catalog = factory.Create(factory.CatalogName);
        var organizations = await catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.Enabled && x.IsReady).ToListAsync();
        foreach (var org in organizations)
        {
            token.ThrowIfCancellationRequested();
            using var tenant = factory.Create(org.DatabaseName);
            await catalog.Ado.BeginTranAsync();
            try
            {
                await DatabaseFactory.LockTransactionAsync(catalog, "personal-couple-v1");
                var records = await catalog.Queryable<CoupleRecord>().Where(x => !x.IsDeleted && x.OrganizationId == org.Id).ToListAsync();
                await CoupleContentStore.Load(catalog, records);
                var pairs = await catalog.Queryable<CoupleRelationship>().Where(x => !x.IsDeleted && x.Status == "active" && x.OrganizationId == org.Id).ToListAsync();
                foreach (var row in records)
                {
                    if (!CoupleService.SupportedKind(row.Kind)) continue;
                    var input = CoupleService.Content(row);
                    if (row.CreatedByUserId is not long owner || !await Allowed(catalog, tenant, org.Id, owner)) continue;
                    var pair = pairs.FirstOrDefault(x => x.Id == row.CoupleId && (x.FirstUserId == owner || x.SecondUserId == owner));
                    if (row.Kind == "event" && input.RequireConfirmation && row.Visibility == "shared" && pair is not null)
                    {
                        var recipient = pair.FirstUserId == owner ? pair.SecondUserId : pair.FirstUserId;
                        if (await Allowed(catalog, tenant, org.Id, recipient) && !await catalog.Queryable<CoupleInteraction>()
                            .Where(x => !x.IsDeleted && x.RecordId == row.Id && x.Kind == "rsvp" && x.CreatedByUserId == recipient).AnyAsync())
                            await Deliver(catalog, tenant, row, recipient, $"{org.Id}:{row.Id}:{recipient}:invite:{row.Revision}", "有一条日程等待确认 / An event is waiting for confirmation");
                    }
                    if (row.Visibility == "shared" && pair is not null && (row.Kind == "gift" && CouplePolicy.Revealed(row)
                        || row.Kind == "capsule" && row.Lifecycle == "sealed" && CouplePolicy.Body(row)))
                    {
                        var partner = pair.FirstUserId == owner ? pair.SecondUserId : pair.FirstUserId;
                        foreach (var recipient in row.Kind == "capsule" ? new[] { owner, partner } : new[] { partner })
                            if (await Allowed(catalog, tenant, org.Id, recipient)) await Deliver(catalog, tenant, row, recipient,
                                $"{org.Id}:{row.Id}:{recipient}:{(row.Kind == "capsule" ? "unlock" : "reveal")}", "共享空间有新的内容可查看 / New content is available in Shared space");
                    }
                    if (!input.Reminder || row.Kind == "capsule") continue;
                    var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, JobTimeZone.Resolve(input.TimeZone)); var today = DateOnly.FromDateTime(local);
                    var dates = CoupleDates.Occurrences(row.Kind, input, today);
                    if (row.Kind == "period")
                    {
                        var starts = records.Where(x => x.Kind == "period" && x.CreatedByUserId == owner).Select(x => CoupleDates.Parse(CoupleService.Content(x).Date)).Order().ToArray();
                        var intervals = starts.Zip(starts.Skip(1), (a,b) => b.DayNumber - a.DayNumber).TakeLast(6).ToArray();
                        // 仅最新记录安排下一次估计 避免多条历史记录重复关怀提醒
                        dates.Clear();
                        if (starts.Length > 0 && CoupleDates.Parse(input.Date) == starts[^1] && intervals.Length >= 3 && intervals.All(x => x >= 15 && x <= 60))
                            dates.Add(starts[^1].AddDays((int)Math.Round(intervals.Average())));
                    }

                    var recipients = new List<long> { owner };
                    if (input.RemindBoth && pair is not null && row.Kind is not ("memo" or "gift" or "capsule") && (row.Visibility is "shared" or "dates" or "detail") && CouplePolicy.Visible(row) && CouplePolicy.Body(row))
                        recipients.Add(pair.FirstUserId == owner ? pair.SecondUserId : pair.FirstUserId);
                    foreach (var userId in recipients)
                    {
                        if (!await Allowed(catalog, tenant, org.Id, userId)) continue;
                        if (row.Kind == "event" && userId != owner)
                        {
                            var confirmation = await catalog.Queryable<CoupleInteraction>().Where(x => !x.IsDeleted && x.RecordId == row.Id && x.Kind == "rsvp" && x.CreatedByUserId == userId).FirstAsync();
                            if (confirmation is not null) await CoupleInteractionContentStore.Load(catalog, new[] { confirmation });
                            if (confirmation is not null && JsonSerializer.Deserialize<CoupleInteractionInput>(confirmation.Payload)?.Text == "rejected") continue;
                        }
                        // 伴侣按本人档案时区接收 未填写时沿用记录时区
                        var zone = userId == owner ? input.TimeZone : records.Where(x => x.Kind == "profile" && x.CreatedByUserId == userId)
                            .Select(x => CoupleService.Content(x).TimeZone).FirstOrDefault() ?? input.TimeZone;
                        var recipientLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, JobTimeZone.Resolve(zone));
                        var recipientDate = DateOnly.FromDateTime(recipientLocal);
                        if (TimeOnly.FromDateTime(recipientLocal) < TimeOnly.ParseExact(input.ReminderTime, "HH:mm")) continue;
                        var recipientDates = new List<DateOnly>(dates);
                        if (row.Kind == "checklist")
                        {
                            var items = await catalog.Queryable<CoupleInteraction>().Where(x => !x.IsDeleted && x.RecordId == row.Id && x.Kind == "item").ToListAsync();
                            await CoupleInteractionContentStore.Load(catalog, items);
                            recipientDates.AddRange(items.Select(x => JsonSerializer.Deserialize<CoupleInteractionInput>(x.Payload)!)
                                .Where(x => !x.Done && x.DueDate.Length > 0 && (x.AssigneeId is null || x.AssigneeId == userId)).Select(x => CoupleDates.Parse(x.DueDate)));
                        }
                        foreach (var date in recipientDates.Distinct())
                        foreach (var ahead in input.AheadDays.Distinct().Where(x => date.AddDays(-x) == recipientDate))
                        {
                        var key = $"{org.Id}:{row.Id}:{userId}:{date:yyyy-MM-dd}:{ahead}";
                        await Deliver(catalog, tenant, row, userId, key, row.Kind == "period" ? "有一条关怀估计提醒 请打开共享空间查看 / Open Shared space for an estimated care reminder" : "有一条日期或计划提醒 请打开共享空间查看 / Open Shared space to view your reminder");
                        }
                    }
                }
                await catalog.Ado.CommitTranAsync();
            }
            catch { await catalog.Ado.RollbackTranAsync(); throw; }
        }
    }
    /// <summary>
    /// 复用第一版持久化账本 跨库失败保留稳定消息主键
    /// </summary>
    /// <param name="catalog">主库事务</param>
    /// <param name="tenant">组织库</param>
    /// <param name="row">源记录</param>
    /// <param name="recipient">接收人</param>
    /// <param name="key">去重键</param>
    /// <param name="content">无敏感详情的正文</param>
    /// <returns>完成</returns>
    private async Task Deliver(SqlSugarClient catalog, SqlSugarClient tenant, CoupleRecord row, long recipient, string key, string content)
    {
        var delivery = await catalog.Queryable<CoupleDelivery>().Where(x => x.DeliveryKey == key).FirstAsync();
        if (delivery?.Sent == true) return;
        if (delivery is null)
        {
            delivery = new CoupleDelivery { OrganizationId = row.OrganizationId, CreatedByUserId = row.CreatedByUserId, UserId = recipient, RecordId = row.Id, DeliveryKey = key };
            using var outbox = factory.Create(factory.CatalogName);
            await outbox.Insertable(delivery).ExecuteCommandAsync();
        }
        if (!await tenant.Queryable<UserNotification>().Where(x => x.Id == delivery.Id).AnyAsync())
            await tenant.Insertable(new UserNotification { Id = delivery.Id, OrganizationId = row.OrganizationId, CreatedByUserId = row.CreatedByUserId, UserId = recipient,
                Title = "共享空间提醒 / Shared space reminder", Content = content, Category = "system", CategoryName = "系统消息" }).ExecuteCommandAsync();
        await catalog.Updateable<CoupleDelivery>().SetColumns(x => new CoupleDelivery { Sent = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = row.CreatedByUserId })
            .Where(x => x.Id == delivery.Id).ExecuteCommandAsync();
    }}
