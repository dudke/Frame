// 页面路由 /personal/couple/period
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// period 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_period")]
public sealed class CouplePeriodContent : CoupleContent
{
    /// <summary>用户设置的通常周期，仅用于记录不足时的估算。</summary>
    [SugarColumn(DefaultValue = "28")] public int CycleLength { get; set; } = 28;
    /// <summary>
    /// 事件或经期开始日期
    /// </summary>
    [SugarColumn(Length = 10)] public string Date { get; set; } = "";
    /// <summary>
    /// 经期结束日期或心愿完成日期
    /// </summary>
    [SugarColumn(Length = 10)] public string EndDate { get; set; } = "";
    /// <summary>
    /// 经量 light medium heavy
    /// </summary>
    [SugarColumn(Length = 10)] public string Flow { get; set; } = "medium";
    /// <summary>
    /// 疼痛程度 零至十
    /// </summary>
    public int Pain { get; set; }
    /// <summary>
    /// 经期心情
    /// </summary>
    [SugarColumn(Length = 120)] public string Mood { get; set; } = "";
}
