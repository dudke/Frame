// 页面路由 /personal/couple/plans
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// wish 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_wish")]
public sealed class CoupleWishContent : CoupleContent
{
    /// <summary>
    /// 事件或经期开始日期
    /// </summary>
    [SugarColumn(Length = 10)] public string Date { get; set; } = "";
    /// <summary>
    /// 经期结束日期或心愿完成日期
    /// </summary>
    [SugarColumn(Length = 10)] public string EndDate { get; set; } = "";
    /// <summary>
    /// 类型或自定义分类
    /// </summary>
    [SugarColumn(Length = 60)] public string Category { get; set; } = "custom";
    /// <summary>
    /// 心愿链接
    /// </summary>
    [SugarColumn(Length = 1000)] public string Link { get; set; } = "";
    /// <summary>
    /// 心愿优先级
    /// </summary>
    public int Priority { get; set; } = 2;
    /// <summary>
    /// todo doing done
    /// </summary>
    [SugarColumn(Length = 10)] public string Status { get; set; } = "todo";
    /// <summary>
    /// 预算下限
    /// </summary>
    [SugarColumn(Length = 18, DecimalDigits = 2)] public decimal MinimumBudget { get; set; }
    /// <summary>
    /// 预算上限或礼物预算
    /// </summary>
    [SugarColumn(Length = 18, DecimalDigits = 2)] public decimal MaximumBudget { get; set; }
    /// <summary>
    /// 地点文字 不进行距离推测
    /// </summary>
    [SugarColumn(Length = 300)] public string Location { get; set; } = "";
}
