// 页面路由 /system/menus
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Entities;
using FluentValidation;
using API.Tools.Common;
namespace API.Domains.SystemManagement.Services;
/// <summary>
/// 菜单格式验证
/// </summary>
public sealed class MenuValidator : AbstractValidator<MenuDto>
{
    /// <summary>
    /// 配置菜单规则
    /// </summary>
    /// <param name="rules">统一字段校验配置</param>
    public MenuValidator(ValidationOptions rules)
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(rules.NameMaxLength).WithMessage(_ => ApiMessages.Text("菜单名称不能为空且长度须符合配置限制"));
        RuleFor(x => x.Code).NotEmpty().MaximumLength(rules.CodeMaxLength).Must(rules.IsCodeAllowed).WithMessage(_ => ApiMessages.Text("菜单编码格式错误"));
        RuleFor(x => x.Path).MaximumLength(rules.PathMaxLength).WithMessage(_ => ApiMessages.Text("路径长度超过配置限制"));
        RuleFor(x => x.Component).MaximumLength(rules.PathMaxLength).WithMessage(_ => ApiMessages.Text("组件长度超过配置限制"));
        RuleFor(x => x.PermissionCode).MaximumLength(rules.CodeMaxLength).WithMessage(_ => ApiMessages.Text("权限编码长度超过配置限制"));
        RuleFor(x => x.Kind).Must(x => x is "directory" or "menu" or "button").WithMessage(_ => ApiMessages.Text("菜单类型必须为 directory menu 或 button"));
    }
}
