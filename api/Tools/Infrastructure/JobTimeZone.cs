using API.Tools.Common;
using System.Globalization;
namespace API.Infrastructure;

/// <summary>
/// 固定UTC偏移量 兼容历史保存的IANA时区
/// </summary>
public static class JobTimeZone
{
    /// <summary>
    /// 解析 正八区 正七区 等 UTC 偏移 兼容已保存的系统时区标识
    /// </summary>
    /// <param name="value">待保存的值</param>
    /// <returns>解析后的时区信息</returns>
    public static TimeZoneInfo Resolve(string value)
    {
        if (value.StartsWith('+') || value.StartsWith('-'))
        {
            if (!decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var hours)
                || hours < -12 || hours > 14 || hours * 60 != decimal.Truncate(hours * 60)) throw new BusinessException("时区偏移量无效");
            var offset = TimeSpan.FromMinutes((double)(hours * 60));
            return TimeZoneInfo.CreateCustomTimeZone("UTC" + value, offset, "UTC" + value, "UTC" + value);
        }
        return TimeZoneInfo.FindSystemTimeZoneById(value);
    }
}
