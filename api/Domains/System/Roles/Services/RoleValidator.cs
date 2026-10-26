// 页面路由 /system/roles
using API.Domains.SystemManagement.Dtos;
using FluentValidation;
using API.Tools.Common;
namespace API.Domains.SystemManagement.Services;
/// <summary>
/// 角色格式验证
/// </summary>
public sealed class RoleValidator : AbstractValidator<RoleDto>
{
    /// <summary>
    /// 配置角色规则
    /// </summary>
    /// <param name="rules">统一字段校验配置</param>
    public RoleValidator(ValidationOptions rules)
    {
        RuleFor(x => x.DataScope).IsInEnum().WithMessage(_ => ApiMessages.Text("数据范围无效"));
        RuleFor(x => x.Name).NotEmpty().MaximumLength(rules.NameMaxLength).WithMessage(_ => ApiMessages.Text("角色名称不能为空且长度须符合配置限制"));
        RuleFor(x => x.Code).NotEmpty().MaximumLength(rules.CodeMaxLength).Must(rules.IsCodeAllowed).WithMessage(_ => ApiMessages.Text("角色编码格式错误"));
    }
}
