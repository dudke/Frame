// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/home
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
// 页面路由 /personal/couple/reminders
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// 共享内容通用展示与提醒字段 不包含其他功能的业务字段
/// </summary>
public abstract class CoupleContent : BaseEntity
{
    /// <summary>
    /// 标题或本人昵称
    /// </summary>
    [SugarColumn(Length = 120)] public string Title { get; set; } = "";
    /// <summary>
    /// 备注或档案内容
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string Notes { get; set; } = "";
    /// <summary>
    /// 提醒开关
    /// </summary>
    public bool Reminder { get; set; }
    /// <summary>
    /// 提前天数 含零表示当天
    /// </summary>
    [SugarColumn(IsJson = true, ColumnDataType = "text")] public int[] AheadDays { get; set; } = [0];
    /// <summary>
    /// 本地提醒时间 HH:mm
    /// </summary>
    [SugarColumn(Length = 5)] public string ReminderTime { get; set; } = "09:00";
    /// <summary>
    /// 项目 UTC 偏移或 IANA 时区
    /// </summary>
    [SugarColumn(Length = 100)] public string TimeZone { get; set; } = "+8";
    /// <summary>
    /// 同时提醒伴侣 必须符合分享级别
    /// </summary>
    public bool RemindBoth { get; set; }
}
