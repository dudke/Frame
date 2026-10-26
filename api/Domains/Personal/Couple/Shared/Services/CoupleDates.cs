// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/home
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
// 页面路由 /personal/couple/reminders
using System.Globalization;
using API.Domains.Personal.Couple.Dtos;
using API.Tools.Common;

namespace API.Domains.Personal.Couple.Services;

/// <summary>
/// 纯日期计算 在一起当天为第一天 第 N 天为起始日期加 N 减一天
/// </summary>
public static class CoupleDates
{
    /// <summary>
    /// 严格读取 ISO 日期 不经过 UTC 转换
    /// </summary>
    /// <param name="value">日期文本</param>
    /// <returns>日期</returns>
    public static DateOnly Parse(string value) => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        && date.Year >= 1901 && date.Year <= 2099 ? date : throw new BusinessException("日期必须在1901至2099年之间");
    /// <summary>
    /// 获取后续事件与里程碑 跳过无对应日期年份
    /// </summary>
    /// <param name="kind">记录类型</param>
    /// <param name="input">内容</param>
    /// <param name="from">起点</param>
    /// <returns>事件日期</returns>
    public static List<DateOnly> Occurrences(string kind, CoupleInput input, DateOnly from)
    {
        var dates = new List<DateOnly>();
        if (kind is "profile" or "memo" || kind == "wish" && input.Status == "done") return dates;
        if (kind == "birthday" && input.Lunar)
        {
            var calendar = new ChineseLunisolarCalendar();
            for (var year = Math.Max(1901, from.Year - 1); year <= 2099; year++)
            {
                var leap = calendar.GetLeapMonth(year); var month = input.Month;
                if (input.LeapMonth && leap != month + 1 && input.LeapPolicy == "skip") continue;
                month = input.LeapMonth && leap == month + 1 ? leap : leap > 0 && month >= leap ? month + 1 : month;
                var maximum = calendar.GetDaysInMonth(year, month);
                if (input.Day > maximum && input.ShortPolicy == "skip") continue;
                dates.Add(DateOnly.FromDateTime(calendar.ToDateTime(year, month, Math.Min(input.Day, maximum), 0, 0, 0, 0)));
            }
        }
        else if (input.Date.Length > 0)
        {
            var start = Parse(input.Date);
            if (input.Annual || kind == "birthday")
                for (var year = Math.Max(start.Year, from.Year - 1); year <= 2099; year++)
                {
                    var maximum = DateTime.DaysInMonth(year, start.Month);
                    if (start.Day > maximum && input.ShortPolicy == "skip") continue;
                    dates.Add(new DateOnly(year, start.Month, Math.Min(start.Day, maximum)));
                }
            else dates.Add(start);
            if (kind == "anniversary" && input.Milestones)
            {
                dates.Add(start.AddDays(99)); dates.Add(start.AddDays(999));
                for (var year = Math.Max(start.Year + 1, from.Year - 1); year <= Math.Min(2099, from.Year + 2); year++)
                    if (input.ShortPolicy != "skip" || start.Day <= DateTime.DaysInMonth(year, start.Month)) dates.Add(start.AddYears(year - start.Year));
            }
        }
        return dates.Distinct().Order().ToList();
    }
}
