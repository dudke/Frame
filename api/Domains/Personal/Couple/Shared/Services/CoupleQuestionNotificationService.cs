using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Entities;
using API.Tools.Common;
using API.Infrastructure;
using Microsoft.AspNetCore.SignalR;
namespace API.Domains.Personal.Couple.Services;

public sealed partial class CoupleService
{
    /// <summary>创建者通知当前空间对象回答问题；请求键保证重试幂等。</summary>
    public Task<object> NotifyQuestion(long id, CoupleActionInput input) => repository.Locked<object>(async () =>
    {
        var key = RequestKey(input.ClientRequestId, input.Source);
        var row = await Required(id, true);
        await DeliverQuestion(row, key);
        return new { sent = true };
    });
    // 与创建问题同一事务提交，失败重试不会重复投递；收件人始终由有效关系确定。
    private async Task DeliverQuestion(CoupleRecord row, string requestKey)
    {
        var pair = await Active();
        if (row.Kind != "question" || row.CreatedByUserId != current.Id || row.Visibility != "shared"
            || pair is null || pair.Id != row.CoupleId || !await Member(Partner(pair)))
            throw new BusinessException("只能通知当前对象回答自己创建的共享问题");
        var userId = Partner(pair);
        var key = "question:" + row.Id + ":" + userId + ":" + requestKey;
        if (await repository.Db.Queryable<CoupleDelivery>().Where(x => x.DeliveryKey == key).AnyAsync()) return;
        var since = DateTime.UtcNow.AddMinutes(-1);
        if (await repository.Db.Queryable<CoupleDelivery>().Where(x => x.RecordId == row.Id && x.UserId == userId && x.CreatedAt > since && x.Sent).AnyAsync())
            throw new BusinessException("刚刚已通知对方，请稍后再试");
        var delivery = new CoupleDelivery { UserId = userId, RecordId = row.Id, DeliveryKey = key, Sent = true,
            Content = "对象邀请你回答：" + Content(row).Title };
        await repository.Save(delivery, true);
        repository.AfterCommit(async () =>
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                var groups = (await identity.ActiveSessionIdsAsync(userId)).Select(NotificationHub.SessionGroup).ToArray();
                await hub.Clients.Groups(groups).SendAsync("coupleNotification", new { id = delivery.Id.ToString(), title = "邀请回答",
                    content = delivery.Content, targetUrl = "/pages/personal/couple/question/index?id=" + row.Id }, timeout.Token);
            }
            catch (Exception error) { logger.LogWarning(error, "问答通知已保存，即时推送失败 DeliveryId={DeliveryId}", delivery.Id); }
        });
    }
}
