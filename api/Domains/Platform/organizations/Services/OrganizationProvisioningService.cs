// 页面路由 /platform/organizations
using API.Authentication.Dtos;
using API.Authentication.Repositories;
using API.Authentication.Services;
using API.Common.Services;
using API.Domains.Platform.Dtos;
using API.Domains.Platform.Entities;
using API.Domains.Platform.Repositories;
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Entities;
// 组织目录与独立数据库 业务规则
using API.Tools.Common;
using FluentValidation;
using Mapster;
using Microsoft.AspNetCore.Identity;
namespace API.Domains.Platform.Services;
/// <summary>
/// 组织创建入口 公开注册与管理员新建使用同一校验和建库流程
/// </summary>
/// <param name="repository">建库仓储</param>
/// <param name="identity">账号目录</param>
/// <param name="manager">密码摘要服务</param>
/// <param name="validator">账号格式校验</param>
/// <param name="options">密码配置</param>
/// <param name="configuration">注册开关</param>
/// <param name="rules">账号及组织校验配置</param>
public sealed class OrganizationProvisioningService(OrganizationRepository repository, IdentityRepository identity, UserManager<User> manager,
    IValidator<UserDto> validator, FrameworkOptions options, IConfiguration configuration, ValidationOptions rules)
{
    /// <summary>
    /// 公开注册 创建普通账号并授予新组织内的管理角色
    /// </summary>
    /// <param name="input">注册表单</param>
    /// <returns>新组织信息</returns>
    public async Task<OrganizationDto> RegisterAsync(RegisterDto input)
    {
        if (!configuration.GetValue<bool>("Database:RegistrationEnabled")) throw new BusinessException("当前未开放注册", HttpStatusCode.Forbidden);
        var dto = new UserDto { UserName = (input.UserName ?? "").Trim(), DisplayName = (input.DisplayName ?? "").Trim(), Password = input.Password };
        await validator.ValidateAndThrowAsync(dto);
        AuthService.ValidatePassword(input.Password, options);
        if (await identity.UserNameReservedAsync(dto.UserName.ToUpperInvariant())) throw new BusinessException("登录账号已存在", HttpStatusCode.Conflict);
        var user = new User { UserName = dto.UserName, NormalizedUserName = dto.UserName.ToUpperInvariant(), DisplayName = dto.DisplayName, IsAdministrator = false };
        foreach (var passwordValidator in manager.PasswordValidators)
            AuthService.Ensure(await passwordValidator.ValidateAsync(manager, user, input.Password));
        user.PasswordHash = manager.PasswordHasher.HashPassword(user, input.Password);
        return await CreateAsync(new OrganizationDto { Name = input.OrganizationName, Code = input.OrganizationCode }, user);
    }
    /// <summary>
    /// 从配置创建首个全局管理员 仅启动初始化调用
    /// </summary>
    /// <param name="name">初始账号</param>
    /// <param name="password">初始密码</param>
    /// <returns>组织初始化任务</returns>
    internal async Task BootstrapAsync(string name, string password)
    {
        var user = new User { UserName = name, NormalizedUserName = name.ToUpperInvariant(), DisplayName = "管理员", IsAdministrator = true };
        user.PasswordHash = manager.PasswordHasher.HashPassword(user, password);
        await CreateAsync(new OrganizationDto { Name = configuration["Bootstrap:DefaultOrganizationName"] ?? "演示组织", Code = configuration["Bootstrap:DefaultOrganizationCode"] ?? "demo" }, user);
    }
    /// <summary>
    /// 校验组织编码并创建独立数据库 数据库名不接受客户端覆盖
    /// </summary>
    /// <param name="input">组织信息</param>
    /// <param name="owner">可选注册账号</param>
    /// <returns>已初始化组织</returns>
    internal async Task<OrganizationDto> CreateAsync(OrganizationDto input, User? owner = null)
    {
        var name = (input.Name ?? "").Trim();
        var code = (input.Code ?? "").Trim().ToLowerInvariant();
        if (name.Length < 1 || name.Length > rules.NameMaxLength) throw new BusinessException("组织名称长度不符合配置限制");
        if (!rules.IsOrganizationCodeAllowed(code)) throw new BusinessException("组织编码不符合配置规则");
        var org = new Organization { Name = name, Code = code, ParentId = input.ParentId, Enabled = input.Enabled, CreatedByUserId = owner?.Id };
        return (await repository.CreateAsync(org, owner, DatabaseSeeder.CreateMenus(org.Id))).Adapt<OrganizationDto>();
    }
}
