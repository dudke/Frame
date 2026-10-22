// 页面路由 /login
using API.Authentication.Dtos;
using FluentValidation;
using API.Tools.Common;
namespace API.Authentication.Services;
/// <summary>
/// 登录格式验证
/// </summary>
public sealed class LoginValidator : AbstractValidator<LoginDto>
{
    /// <summary>
    /// 配置登录规则
    /// </summary>
    /// <param name="rules">统一字段校验配置</param>
    /// <param name="limits">密码长度配置</param>
    public LoginValidator(ValidationOptions rules, FrameworkOptions limits)
    {
        RuleFor(x => x.ClientType).Must(value => value is "web" or "mini-program").WithMessage(_ => ApiMessages.Text("客户端类型无效"));
        RuleFor(x => x.UserName).NotEmpty().MaximumLength(rules.UserNameMaxLength).WithMessage(_ => ApiMessages.Text("登录账号不能为空且长度须符合配置限制"));
        RuleFor(x => x.Password).NotEmpty().MaximumLength(200).WithMessage(_ => ApiMessages.Text("密码不能为空且长度须符合配置限制"));
    }
}
