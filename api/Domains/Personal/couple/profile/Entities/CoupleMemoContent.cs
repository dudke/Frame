// 页面路由 /personal/couple/profile
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// memo 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_memo")]
public sealed class CoupleMemoContent : CoupleContent
{
}
