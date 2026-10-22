// 页面路由 /login
using API.Authentication.Dtos;
using API.Authentication.Services;
using API.Domains.OrganizationManagement.Services;
using API.Domains.Platform.Dtos;
using API.Domains.Platform.Services;
// 登录认证与身份 HTTP 接口
using API.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using API.Tools.Common;

namespace API.Authentication.Controllers;
/// <summary>
/// 登录 刷新 退出和当前用户信息
/// </summary>
/// <param name="service">身份认证业务</param>
/// <param name="current">当前用户</param>
/// <param name="registration">注册组织业务</param>
/// <param name="configuration">注册开关与限制</param>
/// <param name="rules">字段校验配置</param>
/// <param name="profile">本人资料维护</param>
/// <param name="access">组织管理授权服务</param>
[ApiController]
[AuthenticatedOnly]
[Authorize]
[Route("api/auth")]
public sealed class AuthController(AuthService service, CurrentUser current, OrganizationProvisioningService registration, IConfiguration configuration, ValidationOptions rules, OrganizationAccessService access, PersonalProfileService profile) : ControllerBase
{
    /// <summary>
    /// 管理页面允许选择的组织及目标组织权限
    /// </summary>
    /// <param name="resource">资源编码</param>
    /// <returns>组织选项</returns>
    [HttpGet("managed-organizations")]
    public async Task<ApiResponse<List<ManagedOrganizationDto>>> ManagedOrganizationsAsync([FromQuery] string resource)
        => ApiResponse<List<ManagedOrganizationDto>>.Create(HttpContext, await access.OptionsAsync(resource));
    /// <summary>
    /// 登录页初始化时读取组织标识与名称
    /// </summary>
    /// <returns>组织选项</returns>
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpGet("organizations")]
    public async Task<ApiResponse<List<LoginOrganizationOption>>> OrganizationsAsync()
        => ApiResponse<List<LoginOrganizationOption>>.Create(HttpContext, await service.LoginOrganizationsAsync());
    /// <summary>
    /// 前端读取统一运行限制
    /// </summary>
    /// <returns>分页和导入限制</returns>
    [HttpGet("settings")]
    public ApiResponse<FrameworkOptions> Settings() => ApiResponse<FrameworkOptions>.Create(HttpContext, current.Options);
    /// <summary>
    /// 登录页注册配置 不返回数据库连接或密钥
    /// </summary>
    /// <returns>注册开关与密码限制</returns>
    [HttpGet("registration-settings"), AllowAnonymous]
    public ApiResponse<object> RegistrationSettings() => ApiResponse<object>.Create(HttpContext, new
    {
        enabled = configuration.GetValue<bool>("Database:RegistrationEnabled"),
        timeoutSeconds = configuration.GetValue<int>("Database:ProvisionTimeoutSeconds"),
        passwordMinLength = current.Options.PasswordMinLength,
        passwordMaxLength = current.Options.PasswordMaxLength,
        userNameMaxLength = rules.UserNameMaxLength,
        nameMaxLength = rules.NameMaxLength,
        codeMaxLength = rules.CodeMaxLength
    });
    /// <summary>
    /// 注册普通账号及新组织 完成后返回登录页选择新组织
    /// </summary>
    /// <param name="input">账号密码和组织名称编码</param>
    /// <returns>已创建组织</returns>
    [HttpPost("register"), AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ApiResponse<OrganizationDto>> RegisterAsync(RegisterDto input)
        => ApiResponse<OrganizationDto>.Create(HttpContext, await registration.RegisterAsync(input));
    /// <summary>
    /// 读取本人可编辑资料 不需要用户维护权限
    /// </summary>
    /// <returns>本人资料</returns>
    [HttpGet("profile")]
    public async Task<ApiResponse<PersonalProfileDto>> ProfileAsync() => ApiResponse<PersonalProfileDto>.Create(HttpContext, await profile.GetAsync());
    /// <summary>
    /// 保存本人基础资料 身份来自认证上下文
    /// </summary>
    /// <param name="input">可编辑资料</param>
    /// <returns>保存结果</returns>
    [HttpPut("profile")]
    public async Task<ApiResponse<object>> SaveProfileAsync(PersonalProfileDto input)
    {
        await profile.SaveAsync(input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    #region 认证接口
    /// <summary>
    /// 账号密码登录 返回访问令牌和一次性刷新令牌
    /// </summary>
    /// <param name="input">登录入参</param>
    /// <returns>令牌响应</returns>
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public async Task<ApiResponse<TokenDto>> LoginAsync(LoginDto input) => ApiResponse<TokenDto>.Create(HttpContext, await service.LoginAsync(input));
    /// <summary>
    /// 使用刷新令牌换取新的令牌对
    /// </summary>
    /// <param name="input">刷新令牌</param>
    /// <returns>新的令牌响应</returns>
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("refresh")]
    public async Task<ApiResponse<TokenDto>> RefreshAsync(RefreshDto input) => ApiResponse<TokenDto>.Create(HttpContext, await service.RefreshAsync(input));
    /// <summary>
    /// 读取用户信息 角色 权限编码和可用菜单
    /// </summary>
    /// <returns>当前用户状态</returns>
    [HttpGet("me")]
    public async Task<ApiResponse<ProfileDto>> MeAsync() => ApiResponse<ProfileDto>.Create(HttpContext, await current.ProfileAsync());
    /// <summary>
    /// 退出当前会话 令牌立即失效
    /// </summary>
    /// <param name="input">设备持有的刷新凭据 过期访问令牌仍可退出</param>
    /// <returns>操作响应</returns>
    [HttpPost("logout"), AllowAnonymous]
    public async Task<ApiResponse<object>> LogoutAsync(RefreshDto input)
    {
        await service.LogoutAsync(input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 修改本人密码 修改成功后所有设备重新登录
    /// </summary>
    /// <param name="input">新密码和原密码</param>
    /// <returns>操作响应</returns>
    [HttpPut("password")]
    public async Task<ApiResponse<object>> ChangePasswordAsync(PasswordDto input)
    {
        await service.ChangePasswordAsync(input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    #endregion
}
