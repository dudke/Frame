// 公共基础复用 业务规则
using API.Dtos;
using FluentValidation;
using API.Tools.Common;

namespace API.Services;
#region 身份与管理参数验证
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
        RuleFor(x => x.UserName).NotEmpty().MaximumLength(rules.UserNameMaxLength).WithMessage(_ => ApiMessages.Text("登录账号不能为空且长度须符合配置限制"));
        RuleFor(x => x.Password).NotEmpty().MaximumLength(200).WithMessage(_ => ApiMessages.Text("密码不能为空且长度须符合配置限制"));
    }
}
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
        RuleFor(x => x.Password).MaximumLength(limits.PasswordMaxLength).WithMessage(_ => ApiMessages.Text("密码长度超过配置限制"));
    }
}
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
#endregion
