// 页面路由 /login
using API.Authentication.Dtos;
using API.Authentication.Repositories;
using API.Common.Repositories;
using API.Tools.Common;
using FluentValidation;

namespace API.Authentication.Services;

/// <summary>
/// 本人基础资料维护 不接受客户端账号标识
/// </summary>
/// <param name="current">当前身份</param>
/// <param name="identity">账号仓储</param>
/// <param name="unit">主库事务</param>
/// <param name="rules">字段限制</param>
/// <param name="phones">手机号变更验证</param>
/// <param name="emails">邮箱验证服务。</param>
public sealed class PersonalProfileService(CurrentUser current, IdentityRepository identity, DatabaseUnitOfWork unit, ValidationOptions rules, PhoneVerificationService phones, EmailVerificationService emails)
{
    /// <summary>读取本人小程序模块偏好。</summary>
    public async Task<MiniProgramPreferencesDto?> GetMiniProgramPreferencesAsync()
    {
        var value = (await current.UserAsync()).MiniProgramPreferences;
        return string.IsNullOrEmpty(value) ? null : System.Text.Json.JsonSerializer.Deserialize<MiniProgramPreferencesDto>(value);
    }
    /// <summary>保存本人小程序模块偏好。</summary>
    public Task SaveMiniProgramPreferencesAsync(MiniProgramPreferencesDto input) => unit.ExecuteAsync(async () =>
    {
        string[] allowed = ["accounting", "notes", "todos", "chat", "couple", "games"];
        if (input.Enabled is null || input.Enabled.Length > allowed.Length || input.Enabled.Any(x => !allowed.Contains(x)) || input.Enabled.Distinct().Count() != input.Enabled.Length || (input.Last != "" && !input.Enabled.Contains(input.Last)))
            throw new BusinessException("小程序模块设置无效");
        if (await identity.SaveMiniProgramPreferencesAsync(current.Id, System.Text.Json.JsonSerializer.Serialize(input)) != 1) throw new BusinessException("账号不可用");
        return true;
    }, "management:shared-accounts", catalog: true);
    /// <summary>
    /// 按认证身份读取本人完整资料 不扩大身份摘要响应
    /// </summary>
    /// <returns>本人基础资料</returns>
    public async Task<PersonalProfileDto> GetAsync()
    {
        var account = await current.UserAsync();
        return new() { DisplayName = account.DisplayName, Phone = account.Phone, Email = account.Email,
            Gender = account.Gender, AvatarData = account.AvatarData ?? "" };
    }
    /// <summary>
    /// 校验本人基础资料 并在主库事务内只修改资料列
    /// </summary>
    /// <param name="input">可修改资料</param>
    /// <returns>保存任务</returns>
    public Task SaveAsync(PersonalProfileDto input) => unit.ExecuteAsync(async () =>
    {
        input.DisplayName = input.DisplayName?.Trim() ?? "";
        input.Phone = input.Phone?.Trim() ?? "";
        input.Email = input.Email?.Trim() ?? "";
        if (string.IsNullOrEmpty(input.AvatarData)) input.AvatarData = (await identity.AccountAsync(current.Id))?.AvatarData ?? "";
        var validator = new InlineValidator<PersonalProfileDto>();
        validator.RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(rules.NameMaxLength);
        validator.RuleFor(x => x.Phone).MaximumLength(32).Must(ContactFormats.IsPhone).WithMessage(_ => ApiMessages.Text("手机号格式不正确"));
        validator.RuleFor(x => x.Email).MaximumLength(254).Must(ContactFormats.IsEmail).WithMessage(_ => ApiMessages.Text("邮箱格式不正确"));
        validator.RuleFor(x => x.Gender).Must(x => x is "male" or "female").WithMessage(_ => ApiMessages.Text("请选择男或女"));
        var result = await validator.ValidateAsync(input);
        if (!result.IsValid) throw new BusinessException(result.Errors[0].ErrorMessage);
        AvatarImages.Validate(input.AvatarData);
        var previous = await identity.AccountAsync(current.Id) ?? throw new BusinessException("账号不可用");
        if (input.Phone != previous.Phone)
        {
            if (input.Phone.Length == 0) throw new BusinessException("手机号不能直接清空 请验证新手机号");
            await phones.VerifyAsync(input.PhoneChallengeId, input.PhoneCode, input.Phone, "profile-phone");
            previous.PhoneVerified = true;
        }
        if (input.Email != previous.Email)
        {
            if (input.Email.Length == 0) throw new BusinessException("邮箱不能直接清空，请验证新邮箱");
            await emails.VerifyAsync(input.EmailChallengeId, input.EmailCode, input.Email);
        }
        if (await identity.SaveProfileAsync(current.Id, input) != 1) throw new BusinessException("账号不可用");
        if (input.Phone != previous.Phone) { await identity.MarkPhoneVerifiedAsync(current.Id, input.Phone); await identity.ClearPhoneBindingsAsync(current.Id); }
        return true;
    }, "management:shared-accounts", catalog: true);
}
