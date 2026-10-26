using API.Authentication.Dtos;
using API.Authentication.Repositories;
using API.Domains.Configuration.Services;
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Entities;
using API.Tools.Common;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
namespace API.Authentication.Services;
/// <summary>
/// 短信注册与微信注册共用演示组织和个人空间授权边界
/// </summary>
/// <param name="repository">演示组织注册仓储</param>
/// <param name="phones">手机号验证</param>
/// <param name="policies">平台注册策略</param>
/// <param name="manager">密码摘要与规则</param>
/// <param name="rules">账号格式规则</param>
/// <param name="options">密码长度限制</param>
public sealed class PublicRegistrationService(PublicRegistrationRepository repository, PhoneVerificationService phones,
    RegistrationPolicyService policies, UserManager<User> manager, ValidationOptions rules, FrameworkOptions options)
{
    /// <summary>
    /// 只在演示组织注册手机号已验证的个人空间用户
    /// </summary>
    /// <param name="input">注册信息和短信证明</param>
    /// <returns>注册结果</returns>
    public async Task<object> RegisterAsync(DemoRegisterInput input)
    {
        if (!(await policies.GetAsync()).DemoRegistrationEnabled) throw new BusinessException("当前未开放注册");
        var user = await NewUserAsync(input.UserName, input.DisplayName, input.Password);
        user.Phone = input.Phone.Trim(); user.PhoneVerified = true;
        await phones.VerifyAsync(input.ChallengeId, input.Code, user.Phone, "demo-register");
        var org = await repository.CreateAsync(user);
        return new { organizationId = org.ToString(), userName = user.UserName };
    }
    /// <summary>
    /// 微信身份和手机号均已由微信服务端确认后注册
    /// </summary>
    /// <param name="hash">微信身份摘要</param>
    /// <param name="phone">微信已验证手机号</param>
    /// <returns>已创建普通账号及演示组织</returns>
    public async Task<(User User, long OrganizationId)> RegisterWechatAsync(string hash, string phone)
    {
        if (!(await policies.GetAsync()).MiniProgramRegistrationEnabled) throw new BusinessException("小程序注册尚未开放");
        var length = Math.Clamp(32, options.PasswordMinLength, options.PasswordMaxLength);
        var password = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(100))[..(length - 4)] + "aA1!";
        var user = await NewUserAsync("wx_" + hash[..20].ToLowerInvariant(), "微信用户" + phone[^4..], password);
        user.Phone = phone; user.PhoneVerified = true; user.RequiresCredentials = true;
        return (user, await repository.CreateAsync(user));
    }
    /// <summary>
    /// 注册普通账号不接受平台标记
    /// </summary>
    /// <param name="name">账号</param>
    /// <param name="displayName">显示名称</param>
    /// <param name="password">密码</param>
    /// <returns>已校验账号</returns>
    internal async Task<User> NewUserAsync(string name, string displayName, string password)
    {
        var dto = new UserDto { UserName = name.Trim(), DisplayName = displayName.Trim(), Password = password };
        if (dto.UserName.Length == 0 || !rules.IsUserNameAllowed(dto.UserName) || dto.UserName.Length > rules.UserNameMaxLength || dto.DisplayName.Length == 0 || dto.DisplayName.Length > rules.NameMaxLength) throw new BusinessException("账号或显示名称格式无效");
        AuthService.ValidatePassword(password, options);
        var user = new User { UserName = dto.UserName, NormalizedUserName = manager.NormalizeName(dto.UserName)!, DisplayName = dto.DisplayName, IsAdministrator = false };
        foreach (var rule in manager.PasswordValidators) AuthService.Ensure(await rule.ValidateAsync(manager, user, password));
        user.PasswordHash = manager.PasswordHasher.HashPassword(user, password);
        return user;
    }
}
