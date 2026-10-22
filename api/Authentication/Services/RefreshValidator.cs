// 页面路由 /login
using API.Authentication.Dtos;
using FluentValidation;
using API.Tools.Common;
namespace API.Authentication.Services;
/// <summary>
/// 刷新令牌格式验证
/// </summary>
public sealed class RefreshValidator : AbstractValidator<RefreshDto>
{
    /// <summary>
    /// 配置刷新规则
    /// </summary>
    public RefreshValidator() => RuleFor(x => x.RefreshToken).NotEmpty().Length(64).WithMessage(_ => ApiMessages.Text("刷新令牌格式错误"));
}
