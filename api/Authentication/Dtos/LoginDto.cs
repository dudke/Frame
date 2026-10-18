namespace API.Authentication.Dtos;

/// <summary>
/// 账号密码登录入参
/// </summary>
public sealed class LoginDto
{
    /// <summary>
    /// 登录页预加载组织选项 与账号密码一起提交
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

/// <summary>
/// 登录页可选组织 仅包含公开标识与名称
/// </summary>
/// <param name="Id">组织标识</param>
/// <param name="Name">组织名称</param>
/// <param name="Code">组织编码</param>
public sealed record LoginOrganizationOption(long Id, string Name, string Code);
