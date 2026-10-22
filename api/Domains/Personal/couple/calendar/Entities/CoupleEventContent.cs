// 页面路由 /personal/couple/calendar
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// event 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_event")]
public sealed class CoupleEventContent : CoupleContent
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
    /// 地点文字 不进行距离推测
    /// </summary>
    [SugarColumn(Length = 300)] public string Location { get; set; } = "";
    /// <summary>
    /// 全天日程 使用 Date 与 EndDate
    /// </summary>
    public bool AllDay { get; set; } = true;
    /// <summary>
    /// 定时日程开始 UTC
    /// </summary>
    [SugarColumn(IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? StartsAtUtc { get; set; }
    /// <summary>
    /// 定时日程结束 UTC
    /// </summary>
    [SugarColumn(IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? EndsAtUtc { get; set; }
    /// <summary>
    /// 邀请伴侣确认日程
    /// </summary>
    public bool RequireConfirmation { get; set; }
}
