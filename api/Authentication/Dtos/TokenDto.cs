using API.Authentication.Entities;
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Entities;
namespace API.Authentication.Dtos;

/// <summary>
/// 登录与刷新响应
/// </summary>
/// <param name="AccessToken">JWT 访问令牌</param>
/// <param name="RefreshToken">仅可使用一次的刷新令牌</param>
/// <param name="ExpiresAt">访问令牌到期时间</param>
/// <param name="User">用户公开信息</param>
public sealed record TokenDto(string AccessToken, string RefreshToken, DateTime ExpiresAt, UserDto User);
