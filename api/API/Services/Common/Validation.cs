// 公共基础复用 业务规则
using API.Dtos;
using FluentValidation;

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
    public LoginValidator()
    {
        RuleFor(x => x.UserName).NotEmpty().MaximumLength(100).WithMessage("登录账号不能为空且最多一百字符");
        RuleFor(x => x.Password).NotEmpty().MaximumLength(200).WithMessage("密码不能为空且最多两百字符");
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
    public RefreshValidator() => RuleFor(x => x.RefreshToken).NotEmpty().Length(64).WithMessage("刷新令牌格式错误");
}
/// <summary>
/// 用户格式验证 密码强度由 Identity 统一检查
/// </summary>
public sealed class UserValidator : AbstractValidator<UserDto>
{
    /// <summary>
    /// 配置用户规则
    /// </summary>
    public UserValidator()
    {
        RuleFor(x => x.UserName).NotEmpty().MaximumLength(100).Matches("^[a-zA-Z0-9_.@-]+$").WithMessage("账号只允许字母 数字和下划线等常用账号字符");
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(100).WithMessage("显示名称不能为空且最多一百字符");
        RuleFor(x => x.Password).MaximumLength(200).WithMessage("密码最多两百字符");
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
    public RoleValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithMessage("角色名称不能为空且最多一百字符");
        RuleFor(x => x.Code).NotEmpty().MaximumLength(100).Matches("^[a-zA-Z0-9_:-]+$").WithMessage("角色编码格式错误");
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
    public MenuValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithMessage("菜单名称不能为空且最多一百字符");
        RuleFor(x => x.Code).NotEmpty().MaximumLength(100).Matches("^[a-zA-Z0-9_:-]+$").WithMessage("菜单编码格式错误");
        RuleFor(x => x.Path).MaximumLength(300).WithMessage("路径最多三百字符");
        RuleFor(x => x.Component).MaximumLength(300).WithMessage("组件最多三百字符");
        RuleFor(x => x.PermissionCode).MaximumLength(100).WithMessage("权限编码最多一百字符");
        RuleFor(x => x.Kind).Must(x => x is "directory" or "menu" or "button").WithMessage("菜单类型必须为 directory menu 或 button");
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
    public OrganizationValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithMessage("组织名称不能为空且最多一百字符");
        RuleFor(x => x.Code).NotEmpty().MaximumLength(100).Matches("^[a-zA-Z0-9_:-]+$").WithMessage("组织编码格式错误");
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
    public PositionValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithMessage("岗位名称不能为空且最多一百字符");
        RuleFor(x => x.Code).NotEmpty().MaximumLength(100).Matches("^[a-zA-Z0-9_:-]+$").WithMessage("岗位编码格式错误");
    }
}
#endregion
