using API.Authentication.Entities;
namespace API.Authentication.Dtos;

/// <summary>
/// 刷新令牌入参
/// </summary>
public sealed class RefreshDto
{
    /// <summary>
    /// 登录或上次刷新返回的刷新令牌
    /// </summary>
    public string RefreshToken { get; set; } = "";
}
