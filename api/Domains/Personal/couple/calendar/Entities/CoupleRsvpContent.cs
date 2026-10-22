// 页面路由 /personal/couple/calendar
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// rsvp 独立互动明细
/// </summary>
[SugarTable("personal_couple_rsvp")]
public sealed class CoupleRsvpContent : CoupleInteractionContent
{
    /// <summary>
    /// 已确认日程的原修订号
    /// </summary>
    public int ParentRevision { get; set; }
}
