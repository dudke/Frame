// 页面路由 /personal/couple/calendar
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// anniversary 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_anniversary")]
public sealed class CoupleAnniversaryContent : CoupleContent
{
    /// <summary>
    /// 纪念日分类
    /// </summary>
    [SugarColumn(Length = 60)] public string Category { get; set; } = "custom";
    /// <summary>
    /// 特殊日期处理策略
    /// </summary>
    [SugarColumn(Length = 10)] public string ShortPolicy { get; set; } = "last";
    /// <summary>
    /// 事件或经期开始日期
    /// </summary>
    [SugarColumn(Length = 10)] public string Date { get; set; } = "";
    /// <summary>
    /// 每年重复
    /// </summary>
    public bool Annual { get; set; }
    /// <summary>
    /// countup countdown
    /// </summary>
    [SugarColumn(Length = 12)] public string Counter { get; set; } = "countdown";
    /// <summary>
    /// 百天 千天 周年提醒
    /// </summary>
    public bool Milestones { get; set; }
}
