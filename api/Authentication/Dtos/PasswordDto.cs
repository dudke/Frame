using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Authentication.Dtos;

/// <summary>
/// 管理员重置密码与本人修改密码
/// </summary>
public sealed class PasswordDto
{
    /// <summary>
    /// 新密码
    /// </summary>
    public string Password { get; set; } = "";
    /// <summary>
    /// 本人修改密码时必须填写原密码
    /// </summary>
    public string? CurrentPassword { get; set; }
}
