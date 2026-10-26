// 页面路由 /personal/couple/calendar
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// birthday 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_birthday")]
public sealed class CoupleBirthdayContent : CoupleContent
{
    /// <summary>
    /// 事件或经期开始日期
    /// </summary>
    [SugarColumn(Length = 10)] public string Date { get; set; } = "";
    /// <summary>
    /// 每年重复
    /// </summary>
    public bool Annual { get; set; }
    /// <summary>
    /// 农历生日
    /// </summary>
    public bool Lunar { get; set; }
    /// <summary>
    /// 农历月份
    /// </summary>
    public int Month { get; set; } = 1;
    /// <summary>
    /// 农历日
    /// </summary>
    public int Day { get; set; } = 1;
    /// <summary>
    /// 闰月生日
    /// </summary>
    public bool LeapMonth { get; set; }
    /// <summary>
    /// 无闰月时 normal 或 skip
    /// </summary>
    [SugarColumn(Length = 10)] public string LeapPolicy { get; set; } = "normal";
    /// <summary>
    /// 无对应日期时 last 或 skip
    /// </summary>
    [SugarColumn(Length = 10)] public string ShortPolicy { get; set; } = "last";
}
