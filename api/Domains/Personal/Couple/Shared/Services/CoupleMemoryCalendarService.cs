using API.Domains.Personal.Couple.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;

namespace API.Domains.Personal.Couple.Services;

public sealed partial class CoupleService
{
    /// <summary>空间月历按索引游标读取，每批最多 200 条来源；只返回日历摘要。</summary>
    public Task<object> MemoryCalendar(string from, string until, long? cursor = null) => repository.Locked<object>(async () =>
    {
        var start = CoupleDates.Parse(from); var end = CoupleDates.Parse(until);
        if (end < start || end.DayNumber - start.DayNumber > 31) throw new BusinessException("请选择一个月的日期范围");
        var pair = await Active();
        if (pair is null || !await Member(Partner(pair))) return new { items = Array.Empty<object>(), nextCursor = (string?)null };
        var kinds = new[] { "period", "anniversary", "birthday", "event", "wish", "gift", "capsule" };
        var after = cursor.GetValueOrDefault();
        var rows = await repository.Query<CoupleRecord>()
            .Where(r => !r.IsDeleted && r.CoupleId == pair.Id && kinds.Contains(r.Kind))
            .WhereIF(cursor.HasValue, r => r.Id > after)
            .OrderBy(r => r.Id, OrderByType.Asc).Take(201).ToListAsync();
        var more = rows.Count > 200;
        rows = rows.Take(200).ToList();
        await repository.LoadContent(rows);
        var items = new List<object>();
        foreach (var row in rows)
        {
            var mine = row.CreatedByUserId == current.Id;
            if (!mine && !CouplePolicy.Visible(row)) continue;
            var raw = Content(row);
            var projected = CouplePolicy.Project(row, mine);
            var timeZone = JobTimeZone.Resolve(raw.TimeZone);
            string LocalDate(DateTime value) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(value, DateTimeKind.Utc), timeZone).ToString("yyyy-MM-dd");
            void Mark(string date, string endDate, string occasion)
            {
                if (date.Length == 0) return;
                if (endDate.Length == 0) endDate = date;
                if (StringComparer.Ordinal.Compare(date, until) > 0 || StringComparer.Ordinal.Compare(endDate, from) < 0) return;
                items.Add(new { id = row.Id.ToString(), kind = row.Kind, mine,
                    title = projected.Title, occasion, date = StringComparer.Ordinal.Compare(date, from) < 0 ? from : date,
                    endDate = StringComparer.Ordinal.Compare(endDate, until) > 0 ? until : endDate });
            }
            switch (row.Kind)
            {
                case "anniversary": case "birthday":
                    foreach (var date in CoupleDates.Occurrences(row.Kind, raw, start).Where(d => d >= start && d <= end))
                        Mark(date.ToString("yyyy-MM-dd"), "", row.Kind == "birthday" ? "生日" : "纪念日");
                    break;
                case "period":
                    var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone).ToString("yyyy-MM-dd");
                    Mark(raw.Date, raw.EndDate.Length == 0 ? today : raw.EndDate, "生理周期"); break;
                case "event": Mark(raw.Date, raw.EndDate, "日程"); break;
                case "wish":
                    Mark(raw.Date, "", "心愿计划");
                    if (raw.Status == "done" && raw.EndDate != raw.Date) Mark(raw.EndDate, "", "心愿完成");
                    break;
                case "gift":
                    Mark(raw.Date, "", "礼物计划");
                    var reveal = row.RevealedAt ?? raw.RevealAtUtc;
                    if (reveal is DateTime revealAt && LocalDate(revealAt) != raw.Date) Mark(LocalDate(revealAt), "", "礼物揭晓");
                    break;
                case "capsule":
                    if (row.Lifecycle != "withdrawn" && raw.UnlockAtUtc is DateTime unlockAt) Mark(LocalDate(unlockAt), "", "时间胶囊解锁");
                    break;
            }
        }
        return new { items, nextCursor = more ? rows[^1].Id.ToString() : null };
    });
}
