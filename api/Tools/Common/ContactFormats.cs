using System.Text.RegularExpressions;

namespace API.Tools.Common;

/// <summary>
/// 用户维护 导入与本人资料共用的可选联系方式格式校验
/// </summary>
public static class ContactFormats
{
    /// <summary>
    /// 手机号接受大陆十一位号码及可选的国际区号
    /// </summary>
    /// <param name="value">可为空的手机号</param>
    /// <returns>格式是否有效</returns>
    public static bool IsPhone(string? value)
    {
        var text = value?.Trim() ?? "";
        return text.Length == 0 || text.Length <= 32 && Regex.IsMatch(text, @"^(?:\+86)?1[3-9]\d{9}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    }
    /// <summary>
    /// 邮箱需要完整账号和域名 不接受空格或多个分隔符
    /// </summary>
    /// <param name="value">可为空的邮箱</param>
    /// <returns>格式是否有效</returns>
    public static bool IsEmail(string? value)
    {
        var text = value?.Trim() ?? "";
        return text.Length == 0 || text.Length <= 254 && Regex.IsMatch(text, @"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    }
}
