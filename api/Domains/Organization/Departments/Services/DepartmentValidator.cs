// 页面路由 /organization/departments
using API.Domains.OrganizationManagement.Dtos;
using API.Tools.Common;
using FluentValidation;

namespace API.Domains.OrganizationManagement.Services;

/// <summary>
/// 部门字段校验
/// </summary>
public sealed class DepartmentValidator : AbstractValidator<DepartmentDto>
{
    /// <summary>
    /// 从统一配置读取部门名称及编码规则
    /// </summary>
    /// <param name="rules">字段规则</param>
    public DepartmentValidator(ValidationOptions rules)
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(rules.NameMaxLength);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(rules.CodeMaxLength).Must(rules.IsCodeAllowed).WithMessage("部门编码不符合配置规则");
        RuleFor(x => x.Sort).GreaterThanOrEqualTo(0);
    }
}
