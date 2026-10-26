// 页面路由 /system/users
using API.Domains.SystemManagement.Dtos;
using FluentValidation;
using API.Tools.Common;
namespace API.Domains.SystemManagement.Services;
/// <summary>
/// 用户格式验证 密码强度由 Identity 统一检查
/// </summary>
public sealed class UserValidator : AbstractValidator<UserDto>
{
    /// <summary>
    /// 配置用户规则
    /// </summary>
    /// <param name="rules">统一字段校验配置</param>
    /// <param name="limits">密码长度配置</param>
    public UserValidator(ValidationOptions rules, FrameworkOptions limits)
    {
        RuleFor(x => x.UserName).NotEmpty().MaximumLength(rules.UserNameMaxLength).Must(rules.IsUserNameAllowed).WithMessage(_ => ApiMessages.Text("账号长度或字符不符合配置规则"));
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(rules.NameMaxLength).WithMessage(_ => ApiMessages.Text("显示名称不能为空且长度须符合配置限制"));
        RuleFor(x => x.Phone).MaximumLength(32).Must(ContactFormats.IsPhone).WithMessage(_ => ApiMessages.Text("手机号格式不正确"));
        RuleFor(x => x.Email).MaximumLength(254).Must(ContactFormats.IsEmail).WithMessage(_ => ApiMessages.Text("邮箱格式不正确"));
        RuleFor(x => x.Gender).Must(x => x is "male" or "female").WithMessage(_ => ApiMessages.Text("请选择男或女"));
        RuleFor(x => x.DepartmentCode).MaximumLength(rules.CodeMaxLength);
        RuleFor(x => x.PositionCode).MaximumLength(rules.CodeMaxLength);
        RuleFor(x => x.Password).MaximumLength(limits.PasswordMaxLength).WithMessage(_ => ApiMessages.Text("密码长度超过配置限制"));
    }
}
