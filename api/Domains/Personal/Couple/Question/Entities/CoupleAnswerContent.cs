// 页面路由 /personal/couple/question
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// answer 独立互动明细
/// </summary>
[SugarTable("personal_couple_answer")]
public sealed class CoupleAnswerContent : CoupleInteractionContent
{
}
