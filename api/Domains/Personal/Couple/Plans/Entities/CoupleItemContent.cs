// 页面路由 /personal/couple/plans
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// item 独立互动明细
/// </summary>
[SugarTable("personal_couple_item")]
public sealed class CoupleItemContent : CoupleInteractionContent
{
    /// <summary>
    /// 清单负责人
    /// </summary>
    [SugarColumn(IsNullable = true)] public long? AssigneeId { get; set; }
    /// <summary>
    /// 截止日期
    /// </summary>
    [SugarColumn(Length = 10)] public string DueDate { get; set; } = "";
    /// <summary>
    /// 完成状态
    /// </summary>
    public bool Done { get; set; }
    /// <summary>
    /// 展示顺序
    /// </summary>
    public int Sort { get; set; }
}
