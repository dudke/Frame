using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Entities;
using API.Tools.Common;
using SqlSugar;

namespace API.Domains.Personal.Couple.Services;

/// <summary>共享空间健康记录的有界读取与档案约束。</summary>
public sealed partial class CoupleService
{
    /// <summary>空间共用的最近十二次经期。</summary>
    public Task<object> PeriodHistory(string owner = "mine") => repository.Locked<object>(async () =>
    {
        var pair = await Active();
        if (pair is null || !await Member(Partner(pair))) return Array.Empty<object>();
        var spaceId = pair.Id;
        return await repository.Query<CoupleRecord>()
            .InnerJoin<CouplePeriodContent>((r, c) => r.Id == c.Id)
            .Where((r, c) => !r.IsDeleted && r.Kind == "period" && r.CoupleId == spaceId)
            .OrderBy((r, c) => c.Date, OrderByType.Desc).Take(12)
            .Select((r, c) => new { id = r.Id.ToString(), r.Revision, c.Date, c.EndDate, c.CycleLength, mine = r.CreatedByUserId == current.Id }).ToListAsync();
    });

    /// <summary>当前共享空间唯一孕期档案和每周摘要。</summary>
    public Task<object> PregnancyOverview(string owner = "mine") => repository.Locked<object>(async () =>
    {
        var pair = await Active();
        if (pair is null || !await Member(Partner(pair))) return new { profile = (object?)null, weeks = Array.Empty<object>() };
        var spaceId = pair.Id;
        // 旧版本若有多份档案，双方固定读取最早一份；不迁移或覆盖其他历史档案。
        var index = await repository.Query<CoupleRecord>().InnerJoin<CouplePregnancyContent>((r, c) => r.Id == c.Id)
            .Where((r, c) => !r.IsDeleted && r.Kind == "pregnancy" && r.CoupleId == spaceId && c.PregnancyWeek == 0)
            .OrderBy((r, c) => r.Id, OrderByType.Asc).Select((r, c) => r).FirstAsync();
        if (index is null) return new { profile = (object?)null, weeks = Array.Empty<object>() };
        await repository.LoadContent(new[] { index });
        var parentId = index.Id.ToString();
        var weeks = await repository.Query<CoupleRecord>().InnerJoin<CouplePregnancyContent>((r, c) => r.Id == c.Id)
            .Where((r, c) => !r.IsDeleted && r.Kind == "pregnancy" && r.CoupleId == spaceId && c.PregnancyId == parentId)
            .OrderBy((r, c) => c.PregnancyWeek, OrderByType.Desc).Take(42)
            .Select((r, c) => new { id = r.Id.ToString(), r.Revision, c.Title, c.PregnancyWeek, r.UpdatedAt }).ToListAsync();
        return new { profile = await View(index), weeks };
    });

    // 与记录保存共用事务锁，避免同时新增两个档案或同一孕周的重复记录。
    private async Task ValidatePregnancy(long? id, CoupleInput input, CoupleRecord? existing, DateOnly today)
    {

        var pair = await Active();
        if (pair is null || !await Member(Partner(pair))) throw new BusinessException("请先建立有效共享关系");
        var spaceId = pair.Id;
        if (existing is not null && existing.CoupleId != spaceId) throw new BusinessException("不能修改其他空间的孕期记录");
        if (existing is not null)
        {
            var previous = Content(existing);
            if (previous.PregnancyWeek != input.PregnancyWeek || previous.PregnancyId != input.PregnancyId)
                throw new BusinessException("不能变更记录所属孕期或孕周");
        }
        if (input.PregnancyWeek == 0)
        {
            var start = CoupleDates.Parse(input.Date); var due = CoupleDates.Parse(input.EndDate);
            if (input.PregnancyId.Length != 0 || start > today || due.DayNumber - start.DayNumber is < 200 or > 330)
                throw new BusinessException("请填写有效的末次月经日期与预产期");
        }
        else
        {
            if (!long.TryParse(input.PregnancyId, out var parentId)) throw new BusinessException("请先建立孕期档案");
            var parent = await Required(parentId, true);
            if (parent.Kind != "pregnancy" || parent.CoupleId != spaceId || Content(parent).PregnancyWeek != 0) throw new BusinessException("孕期档案无效");
            input.Date = Content(parent).Date; input.EndDate = Content(parent).EndDate;
        }
        if (id is null && await repository.Query<CoupleRecord>().InnerJoin<CouplePregnancyContent>((r, c) => r.Id == c.Id)
            .Where((r, c) => !r.IsDeleted && r.Kind == "pregnancy" && r.CoupleId == spaceId
                && c.PregnancyId == input.PregnancyId && c.PregnancyWeek == input.PregnancyWeek).AnyAsync())
            throw new BusinessException(input.PregnancyWeek == 0 ? "请编辑已有孕期档案" : "本周已有记录，请编辑已有记录");
    }
}
