// 页面路由 /platform/organizations
using API.Domains.Platform.Dtos;
using FluentValidation;
using API.Tools.Common;
namespace API.Domains.Platform.Services;
/// <summary>
/// 组织格式验证
/// </summary>
public sealed class OrganizationValidator : AbstractValidator<OrganizationDto>
{
    /// <summary>
    /// 配置组织规则
    /// </summary>
    /// <param name="rules">统一字段校验配置</param>
    public OrganizationValidator(ValidationOptions rules)
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(rules.NameMaxLength).WithMessage(_ => ApiMessages.Text("组织名称不能为空且长度须符合配置限制"));
        RuleFor(x => x.Code).NotEmpty().MaximumLength(rules.CodeMaxLength).Must(rules.IsOrganizationCodeAllowed).WithMessage(_ => ApiMessages.Text("组织编码格式错误"));
    }
}
