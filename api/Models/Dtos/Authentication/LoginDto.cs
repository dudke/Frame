namespace API.Dtos;

/// <summary>
/// 账号密码登录入参
/// </summary>
public sealed class LoginDto
{
    /// <summary>
    /// 登录时选定的组织 首次校验账号密码后获取选项
    /// </summary>
    public long? OrganizationId { get; set; }

    /// <summary>
    /// 登录账号
    /// </summary>
    public string UserName { get; set; } = "";
    /// <summary>
    /// 登录密码
    /// </summary>
    public string Password { get; set; } = "";
}
