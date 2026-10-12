using System.Text.RegularExpressions;

namespace API.Tools.Common;

/// <summary>
/// 管理字段校验规则 从 Validation 配置节读取
/// </summary>
public sealed class ValidationOptions
{
    /// <summary>
    /// 账号字符白名单 与 Identity 共用
    /// </summary>
    public string AllowedUserNameCharacters { get; set; } = "";
    /// <summary>
    /// 账号最大长度
    /// </summary>
    public int UserNameMaxLength { get; set; }
    /// <summary>
    /// 管理名称最大长度
    /// </summary>
    public int NameMaxLength { get; set; }
    /// <summary>
    /// 管理编码最大长度
    /// </summary>
    public int CodeMaxLength { get; set; }
    /// <summary>
    /// 菜单路径及组件最大长度
    /// </summary>
    public int PathMaxLength { get; set; }
    /// <summary>
    /// 普通管理编码格式
    /// </summary>
    public string CodePattern { get; set; } = "";
    /// <summary>
    /// 组织编码格式
    /// </summary>
    public string OrganizationCodePattern { get; set; } = "";
    /// <summary>
    /// 正则匹配超时 毫秒
    /// </summary>
    public int RegexTimeoutMilliseconds { get; set; }

    /// <summary>
    /// 启动时检查配置 数据库字段容量属于固定结构上限
    /// </summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(AllowedUserNameCharacters)
            || UserNameMaxLength is < 1 or > 100 || NameMaxLength is < 1 or > 100
            || CodeMaxLength is < 1 or > 100 || PathMaxLength is < 1 or > 300
            || RegexTimeoutMilliseconds is < 1 or > 1000)
            throw new InvalidOperationException("Validation 字符白名单或长度超出数据库容量及允许范围");
        foreach (var pattern in new[] { CodePattern, OrganizationCodePattern })
        {
            if (string.IsNullOrWhiteSpace(pattern)) throw new InvalidOperationException("Validation 编码格式不能为空");
            _ = new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(RegexTimeoutMilliseconds));
        }
    }

    /// <summary>
    /// 检查账号字符白名单
    /// </summary>
    /// <param name="value">账号</param>
    /// <returns>字符是否全部允许</returns>
    public bool IsUserNameAllowed(string? value) => value is not null && value.All(AllowedUserNameCharacters.Contains);

    /// <summary>
    /// 检查普通管理编码
    /// </summary>
    /// <param name="value">编码</param>
    /// <returns>是否符合配置</returns>
    public bool IsCodeAllowed(string? value) => Matches(value, CodePattern);

    /// <summary>
    /// 检查组织编码
    /// </summary>
    /// <param name="value">编码</param>
    /// <returns>是否符合配置</returns>
    public bool IsOrganizationCodeAllowed(string? value) => value is { Length: > 0 } && value.Length <= CodeMaxLength && Matches(value, OrganizationCodePattern);

    /// <summary>
    /// 有界完整匹配 避免正则超时导致请求异常
    /// </summary>
    /// <param name="value">待校验值</param>
    /// <param name="pattern">配置正则</param>
    /// <returns>是否完整匹配</returns>
    private bool Matches(string? value, string pattern)
    {
        if (value is null || value.Length > CodeMaxLength) return false;
        try
        {
            var match = Regex.Match(value, pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(RegexTimeoutMilliseconds));
            return match.Success && match.Index == 0 && match.Length == value.Length;
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
