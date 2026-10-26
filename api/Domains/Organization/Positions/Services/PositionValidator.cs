// 页面路由 /organization/positions
using API.Domains.OrganizationManagement.Dtos;
using FluentValidation;
using API.Tools.Common;
namespace API.Domains.OrganizationManagement.Services;
/// <summary>
/// 岗位格式验证
/// </summary>
public sealed class PositionValidator : AbstractValidator<PositionDto>
{
    /// <summary>
    /// 配置岗位规则
    /// </summary>
    /// <param name="rules">统一字段校验配置</param>
    public PositionValidator(ValidationOptions rules)
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(rules.NameMaxLength).WithMessage(_ => ApiMessages.Text("岗位名称不能为空且长度须符合配置限制"));
        RuleFor(x => x.Code).NotEmpty().MaximumLength(rules.CodeMaxLength).Must(rules.IsCodeAllowed).WithMessage(_ => ApiMessages.Text("岗位编码格式错误"));
    }
}
