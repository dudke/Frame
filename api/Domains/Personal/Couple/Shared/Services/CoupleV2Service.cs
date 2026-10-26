// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/home
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
// 页面路由 /personal/couple/reminders
using System.Text.Json;
using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Entities;
using API.Infrastructure;
using API.Tools.Common;

namespace API.Domains.Personal.Couple.Services;

/// <summary>
/// 第二版日程 互动 生命周期与回忆册业务 复用第一版关系锁
/// </summary>
public sealed partial class CoupleService
{
    /// <summary>
    /// 第二版类型白名单
    /// </summary>
    private static readonly string[] V2Kinds = ["event", "gift", "capsule", "question", "checklist", "album"];
    /// <summary>
    /// 保留第一版及当前第二版的业务类型白名单
    /// </summary>
    /// <param name="kind">类型</param>
    /// <returns>是否支持</returns>
    internal static bool SupportedKind(string kind) => V2Kinds.Contains(kind) || kind is "anniversary" or "birthday" or "period" or "wish" or "profile";
    /// <summary>
    /// 统一校验第二版字段和关联 只接收 UTC 时间戳
    /// </summary>
    /// <param name="kind">类型</param>
    /// <param name="id">已有记录</param>
    /// <param name="input">输入</param>
    /// <returns>完成</returns>
    private async Task ValidateV2(string kind, long? id, CoupleInput input)
    {
        if (input.SelectedIds is null
            || input.MinimumBudget > input.MaximumBudget) throw new BusinessException("共享空间扩展字段无效");
        foreach (var time in new[] { input.StartsAtUtc, input.EndsAtUtc, input.RevealAtUtc, input.UnlockAtUtc })
            if (time is DateTime value && value.Kind != DateTimeKind.Utc) throw new BusinessException("时间戳必须使用UTC");
        if (kind == "event")
        {
            if (input.AllDay) { CoupleDates.Parse(input.Date); if (input.EndDate.Length > 0 && CoupleDates.Parse(input.EndDate) < CoupleDates.Parse(input.Date)) throw new BusinessException("日程结束不能早于开始"); }
            else
            {
                if (input.StartsAtUtc is null || input.EndsAtUtc is null || input.EndsAtUtc < input.StartsAtUtc) throw new BusinessException("日程时间范围无效");
                input.Date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(input.StartsAtUtc.Value, JobTimeZone.Resolve(input.TimeZone))).ToString("yyyy-MM-dd");
                input.EndDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(input.EndsAtUtc.Value, JobTimeZone.Resolve(input.TimeZone))).ToString("yyyy-MM-dd");
            }
            if (input.RequireConfirmation && input.Visibility != "shared") throw new BusinessException("邀请确认需要共同日程");
        }
        if (kind == "capsule" && input.UnlockAtUtc is null) throw new BusinessException("请设置胶囊解锁时间");
        if (kind == "gift" && input.RevealAtUtc is not null && input.Visibility != "shared") throw new BusinessException("定时揭晓需要选择共同可见");
        if (kind == "question" && id is long questionId && await repository.Query<CoupleInteraction>().Where(x => !x.IsDeleted && x.RecordId == questionId && x.Kind == "answer").AnyAsync())
        {
            var original = Content(await Required(questionId, true));
            if (original.Title != input.Title || original.Notes != input.Notes) throw new BusinessException("已有答案的问题不能修改 请新建问题");
        }
        if (kind == "album")
        {
            CoupleDates.Parse(input.Date); CoupleDates.Parse(input.EndDate);
            if (StringComparer.Ordinal.Compare(input.Date, input.EndDate) > 0 || input.SelectedIds.Distinct().Count() != input.SelectedIds.Length) throw new BusinessException("回忆册日期或收录项目无效");
            foreach (var selected in input.SelectedIds)
            {
                if (!long.TryParse(selected, out var selectedId)) throw new BusinessException("关联记录无效");
                var record = await Required(selectedId);
                if (!AlbumEligible(record, input.Date, input.EndDate) || input.Visibility == "shared" && (record.Visibility != "shared" || record.CoupleId != (await Active())?.Id)) throw new BusinessException("回忆册收录项目不可共享");
            }
        }
        // 不可复用客户端的隐藏字段开启提醒或跨类型揭晓
        if (kind is "question" or "album") { input.Reminder = false; input.RemindBoth = false; }
        if (kind is "gift" or "capsule") input.RemindBoth = false;
        if (id is long recordId)
        {
            var record = await Required(recordId, true);
            if (record.Kind == "capsule" && record.Lifecycle != "draft") throw new BusinessException("封存或撤回的胶囊不能修改");
        }
    }
    /// <summary>
    /// 互动内容读取
    /// </summary>
    /// <param name="row">互动记录</param>
    /// <returns>内容</returns>
    private static CoupleInteractionInput InteractionContent(CoupleInteraction row) => JsonSerializer.Deserialize<CoupleInteractionInput>(row.Payload)!;
    /// <summary>
    /// 读取安全互动 问答双答后才向另一方返回答案
    /// </summary>
    /// <param name="id">父记录</param>
    /// <returns>互动</returns>
    public Task<object> Interactions(long id) => repository.Locked<object>(async () =>
    {
        var parent = await Required(id);
        if (parent.CreatedByUserId != current.Id && !CouplePolicy.Body(parent)) return new { items = Array.Empty<object>(), answersRevealed = false };
        var rows = await repository.Query<CoupleInteraction>().Where(x => !x.IsDeleted && x.RecordId == id).OrderBy(x => x.CreatedAt).ToListAsync();
        await repository.LoadInteractions(rows);
        var pair = await RecordRelationship(parent);
        var both = parent.Visibility == "shared" && pair is not null && parent.CoupleId == pair.Id && await Member(Partner(pair))
            && rows.Any(x => x.Kind == "answer" && x.CreatedByUserId == pair.FirstUserId) && rows.Any(x => x.Kind == "answer" && x.CreatedByUserId == pair.SecondUserId)
            && !rows.Any(x => x.Kind == "skip" && (x.CreatedByUserId == pair.FirstUserId || x.CreatedByUserId == pair.SecondUserId));
        return new { answersRevealed = both, items = rows.Where(x => x.Kind != "answer" || both || x.CreatedByUserId == current.Id).Select(x => new { id = x.Id.ToString(), x.Kind, x.Revision,
                mine = x.CreatedByUserId == current.Id, authorId = x.CreatedByUserId?.ToString(), content = InteractionContent(x), x.CreatedAt, x.UpdatedAt }) };
    });
    /// <summary>
    /// 问答 确认或清单条目的创建编辑
    /// </summary>
    /// <param name="parentId">父记录</param>
    /// <param name="kind">互动类型</param>
    /// <param name="id">已有条目</param>
    /// <param name="input">输入</param>
    /// <returns>主键及修订</returns>
    public Task<object> SaveInteraction(long parentId, string kind, long? id, CoupleInteractionInput input) => repository.Locked<object>(async () =>
    {
        input.ClientRequestId = RequestKey(input.ClientRequestId, input.Source);
        var parent = await Required(parentId); await EnsureWritable(parent);
        if (!CouplePolicy.Body(parent) && parent.CreatedByUserId != current.Id) throw new BusinessException("胶囊尚未解锁");
        var allowed = kind switch { "answer" or "skip" => parent.Kind == "question",
            "rsvp" => parent.Kind == "event" && Content(parent).RequireConfirmation && parent.CreatedByUserId != current.Id,
            "item" => parent.Kind == "checklist", _ => false };
        if (!allowed || kind is "answer" or "item" && string.IsNullOrWhiteSpace(input.Text)) throw new BusinessException("互动类型或内容无效");
        if (kind == "rsvp" && input.Text is not ("accepted" or "rejected")) throw new BusinessException("日程确认状态无效");
        if (kind == "rsvp" && input.ParentRevision != parent.Revision) throw new BusinessException("日程已修改 请刷新后确认");
        if (input.DueDate.Length > 0) CoupleDates.Parse(input.DueDate);
        var pair = await Active();
        if (input.AssigneeId is long userId && (userId != parent.CreatedByUserId && (parent.Visibility != "shared" || pair is null || pair.Id != parent.CoupleId
            || userId != pair.FirstUserId && userId != pair.SecondUserId) || !await Member(userId))) throw new BusinessException("清单负责人无效");
        var retry = await repository.Query<CoupleInteraction>().Where(x => x.CreatedByUserId == current.Id && x.ClientRequestId == input.ClientRequestId).FirstAsync();
        if (retry is not null) await repository.LoadInteractions(new[] { retry });
        if (id is null && retry is not null)
        {
            if (retry.IsDeleted || retry.RecordId != parentId || retry.Kind != kind || retry.RequestFingerprint != Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(input))))) throw new BusinessException("请求标识已用于其他内容");
            return new { id = retry.Id.ToString(), retry.Revision };
        }
        CoupleInteraction row;
        if (id is long itemId)
        {
            row = await repository.Query<CoupleInteraction>().Where(x => !x.IsDeleted && x.Id == itemId && x.RecordId == parentId && x.Kind == kind).FirstAsync() ?? throw new BusinessException("互动不存在");
            if (row is not null) await repository.LoadInteractions(new[] { row });
            if (row.Revision != input.Revision || kind != "item" && row.CreatedByUserId != current.Id) throw new BusinessException("记录已变更或无权修改");
            row.Revision++;
        }
        else
        {
            if (kind is "answer" or "skip" or "rsvp" && await repository.Query<CoupleInteraction>()
                .Where(x => !x.IsDeleted && x.RecordId == parentId && x.Kind == kind && x.CreatedByUserId == current.Id).AnyAsync()) throw new BusinessException("请编辑或删除已有回应");
            row = new CoupleInteraction { RecordId = parentId, Kind = kind, ClientRequestId = input.ClientRequestId, RequestFingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(input)))) };
        }
        // 回答和跳过互斥 旧动作保留为软删除审计
        if (kind is "answer" or "skip")
        {
            var other = kind == "answer" ? "skip" : "answer";
            var previous = await repository.Query<CoupleInteraction>().Where(x => !x.IsDeleted && x.RecordId == parentId && x.CreatedByUserId == current.Id && x.Kind == other).ToListAsync();
            await repository.LoadInteractions(previous);
            foreach (var item in previous) { item.IsDeleted = true; await repository.Save(item, false); }
        }
        row.Payload = JsonSerializer.Serialize(input); await repository.Save(row, id is null);
        return new { id = row.Id.ToString(), row.Revision };
    });
    /// <summary>
    /// 软删除本人互动 共同清单条目允许双方按修订操作
    /// </summary>
    /// <param name="parentId">父记录</param>
    /// <param name="id">条目</param>
    /// <param name="revision">原修订</param>
    /// <returns>完成</returns>
    public Task<bool> DeleteInteraction(long parentId, long id, int revision) => repository.Locked(async () =>
    {
        await EnsureWritable(await Required(parentId));
        var row = await repository.Query<CoupleInteraction>().Where(x => !x.IsDeleted && x.Id == id && x.RecordId == parentId).FirstAsync() ?? throw new BusinessException("互动不存在");
        if (row is not null) await repository.LoadInteractions(new[] { row });
        if (row.Revision != revision || row.Kind != "item" && row.CreatedByUserId != current.Id) throw new BusinessException("记录已变更或无权修改");
        row.IsDeleted = true; row.Revision++; await repository.Save(row, false); return true;
    });
    /// <summary>
    /// 显式封存 撤回或手动揭晓 均只允许作者且校验修订
    /// </summary>
    /// <param name="id">记录</param>
    /// <param name="action">动作</param>
    /// <param name="revision">原修订</param>
    /// <returns>记录</returns>
    public Task<object> Lifecycle(long id, string action, int revision) => repository.Locked<object>(async () =>
    {
        var row = await Required(id, true); var input = Content(row);
        // 相同最终状态的重试不会重复触发通知
        if (action == "seal" && row.Lifecycle == "sealed" || action == "withdraw" && row.Lifecycle == "withdrawn" || action == "reveal" && row.RevealedAt is not null) return await View(row);
        if (row.Revision != revision) throw new BusinessException("记录已变更 请刷新后重试");
        var pair = await Active();
        if (action == "withdraw" && row.Kind == "capsule" && row.Lifecycle == "sealed" && input.UnlockAtUtc > DateTime.UtcNow) row.Lifecycle = "withdrawn";
        else if (pair is not null && pair.Id == row.CoupleId && await Member(Partner(pair)))
        {
            if (action == "seal" && row.Kind == "capsule" && row.Lifecycle == "draft" && input.UnlockAtUtc > DateTime.UtcNow && row.Visibility == "shared") row.Lifecycle = "sealed";
            else if (action == "reveal" && row.Kind == "gift") { row.RevealedAt = DateTime.UtcNow; row.Visibility = "shared"; input.Visibility = "shared"; row.Payload = JsonSerializer.Serialize(input); }
            else throw new BusinessException("生命周期操作无效");
        }
        else throw new BusinessException("原情侣关系已失效");
        row.Revision++; await repository.Save(row, false); return await View(row);
    });
    /// <summary>
    /// 日历复用纪念日与生日数据 日程按日期区间展开
    /// </summary>
    /// <param name="from">起始日期</param>
    /// <param name="until">结束日期</param>
    /// <returns>安全日历事件</returns>
    public Task<object> Calendar(string from, string until) => repository.Locked<object>(async () =>
    {
        var start = CoupleDates.Parse(from); var end = CoupleDates.Parse(until);
        if (end < start || end.DayNumber - start.DayNumber > 370) throw new BusinessException("日历日期范围无效");
        var pair = await Active(); var rows = await repository.Query<CoupleRecord>().Where(x => !x.IsDeleted && (x.Kind == "event" || x.Kind == "anniversary" || x.Kind == "birthday")).ToListAsync();
        await repository.LoadContent(rows);
        var items = new List<object>();
        foreach (var row in rows)
        {
            if (!await Readable(row, pair)) continue;
            var input = Content(row);
            if (row.Kind == "event")
            {
                if (input.Date.CompareTo(until) <= 0 && (input.EndDate.Length == 0 ? input.Date : input.EndDate).CompareTo(from) >= 0)
                    items.Add(new { date = input.Date, endDate = input.EndDate, record = await View(row) });
            }
            else foreach (var date in CoupleDates.Occurrences(row.Kind, input, start).Where(x => x >= start && x <= end)) items.Add(new { date = date.ToString("yyyy-MM-dd"), endDate = "", record = await View(row) });
        }
        return items;
    });
    /// <summary>
    /// 回顾白名单 不允许经期 私密备注 胶囊或礼物进入回忆册
    /// </summary>
    /// <param name="row">来源</param>
    /// <param name="from">开始</param>
    /// <param name="until">结束</param>
    /// <returns>可收录</returns>
    private static bool AlbumEligible(CoupleRecord row, string from, string until)
    {
        if (row.Kind is not ("event" or "anniversary" or "wish")) return false;
        var input = Content(row); var date = row.Kind == "wish" ? input.EndDate : input.Date;
        if (row.Kind == "anniversary") return CoupleDates.Occurrences(row.Kind, input, CoupleDates.Parse(from)).Any(x => x >= CoupleDates.Parse(from) && x <= CoupleDates.Parse(until));
        if (row.Kind == "event") return input.Date.Length > 0 && StringComparer.Ordinal.Compare(input.Date, until) <= 0
            && StringComparer.Ordinal.Compare(input.EndDate.Length > 0 ? input.EndDate : input.Date, from) >= 0;
        return (row.Kind != "wish" || input.Status == "done") && date.Length > 0 && StringComparer.Ordinal.Compare(date, from) >= 0 && StringComparer.Ordinal.Compare(date, until) <= 0;
    }
    /// <summary>
    /// 回顾候选与已保存回忆册每次重新授权 不生成公开导出地址
    /// </summary>
    /// <param name="from">开始</param>
    /// <param name="until">结束</param>
    /// <param name="albumId">可选回忆册</param>
    /// <returns>按选择顺序的可打印安全记录</returns>
    public Task<object> Memories(string from, string until, long? albumId = null) => repository.Locked<object>(async () =>
    {
        CoupleDates.Parse(from); CoupleDates.Parse(until); if (StringComparer.Ordinal.Compare(from, until) > 0) throw new BusinessException("回忆册日期或收录项目无效");
        CoupleRecord? album = albumId is long id ? await Required(id) : null;
        if (album is not null && album.Kind != "album") throw new BusinessException("记录类型无效");
        var selection = album is null ? null : Content(album).SelectedIds;
        if (album is not null) { from = Content(album).Date; until = Content(album).EndDate; }
        var pair = await Active(); var rows = await repository.Query<CoupleRecord>().Where(x => !x.IsDeleted && (x.Kind == "event" || x.Kind == "anniversary" || x.Kind == "wish")).ToListAsync();
        await repository.LoadContent(rows);
        var items = new List<object>();
        foreach (var row in selection is null ? rows.OrderBy(x => Content(x).Date) : rows.Where(x => selection.Contains(x.Id.ToString())).OrderBy(x => Array.IndexOf(selection, x.Id.ToString())))
            if (AlbumEligible(row, from, until) && await Readable(row, pair) && (album is null || album.CreatedByUserId == current.Id || row.Visibility == "shared" && row.CoupleId == album.CoupleId))
            {
                var memoryDate = row.Kind == "anniversary" ? CoupleDates.Occurrences(row.Kind, Content(row), CoupleDates.Parse(from))
                    .First(x => x >= CoupleDates.Parse(from) && x <= CoupleDates.Parse(until)).ToString("yyyy-MM-dd") : row.Kind == "wish" ? Content(row).EndDate
                    : StringComparer.Ordinal.Compare(Content(row).Date, from) < 0 ? from : Content(row).Date;
                items.Add(await View(row, memoryDate));
            }
        return items;
    });
}
