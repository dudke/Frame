// 页面路由 /personal/couple/question
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// skip 独立互动明细
/// </summary>
[SugarTable("personal_couple_skip")]
public sealed class CoupleSkipContent : CoupleInteractionContent
{
}
