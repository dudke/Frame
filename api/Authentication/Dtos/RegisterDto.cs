namespace API.Authentication.Dtos;

/// <summary>
/// 注册新账号并创建组织 不接受管理员标记或数据库连接
/// </summary>
public sealed class RegisterDto
{
    /// <summary>
    /// 组织名称
    /// </summary>
    public string OrganizationName { get; set; } = "";
    /// <summary>
    /// 组织编码 小写字母开头 后接小写字母数字或下划线
    /// </summary>
    public string OrganizationCode { get; set; } = "";
    /// <summary>
    /// 全局唯一登录账号
    /// </summary>
    public string UserName { get; set; } = "";
    /// <summary>
    /// 显示名称
    /// </summary>
    public string DisplayName { get; set; } = "";
    /// <summary>
    /// 登录密码
    /// </summary>
    public string Password { get; set; } = "";
}
