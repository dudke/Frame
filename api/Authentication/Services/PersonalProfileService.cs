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
public sealed class PersonalProfileService(CurrentUser current, IdentityRepository identity, DatabaseUnitOfWork unit, ValidationOptions rules)
{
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
        if (await identity.SaveProfileAsync(current.Id, input) != 1) throw new BusinessException("账号不可用");
        return true;
    }, "management:shared-accounts", catalog: true);
}
