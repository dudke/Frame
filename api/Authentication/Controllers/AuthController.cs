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
/// <param name="configuration">注册开关与限制</param>
/// <param name="rules">字段校验配置</param>
/// <param name="profile">本人资料维护</param>
/// <param name="access">组织管理授权服务</param>
/// <param name="users">演示组织公开注册</param>
/// <param name="phones">手机号验证</param>
/// <param name="applications">组织申请</param>
/// <param name="policy">平台注册开关</param>
/// <param name="emails">邮箱验证服务。</param>
[ApiController]
[AuthenticatedOnly]
[Authorize]
[Route("api/auth")]
public sealed class AuthController(AuthService service, CurrentUser current, IConfiguration configuration, ValidationOptions rules, OrganizationAccessService access, PersonalProfileService profile, PublicRegistrationService users, PhoneVerificationService phones, EmailVerificationService emails, OrganizationApplicationsService applications, API.Domains.Configuration.Services.RegistrationPolicyService policy) : ControllerBase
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
    /// 账号密码验证成功后读取本人有效组织
    /// </summary>
    /// <returns>组织选项</returns>
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("login-organizations")]
    public async Task<ApiResponse<List<LoginOrganizationOption>>> OrganizationsAsync(LoginDto input)
        => ApiResponse<List<LoginOrganizationOption>>.Create(HttpContext, await service.LoginOrganizationsAsync(input));
    /// <summary>
    /// 前端读取统一运行限制
    /// </summary>
    /// <returns>分页和导入限制</returns>
    [HttpGet("settings")]
    public ApiResponse<FrameworkSettingsDto> Settings() => ApiResponse<FrameworkSettingsDto>.Create(HttpContext, FrameworkSettingsDto.From(current.Options));
    /// <summary>
    /// 登录页注册配置 不返回数据库连接或密钥
    /// </summary>
    /// <returns>注册开关与密码限制</returns>
    [HttpGet("registration-settings"), AllowAnonymous]
    public async Task<ApiResponse<object>> RegistrationSettings()
    {
        var settings = await policy.GetAsync();
        return ApiResponse<object>.Create(HttpContext, new {
            enabled = settings.OrganizationApplicationsEnabled || settings.DemoRegistrationEnabled,
            demoRegistrationEnabled = settings.DemoRegistrationEnabled, organizationApplicationsEnabled = settings.OrganizationApplicationsEnabled,
            timeoutSeconds = configuration.GetValue<int>("Database:ProvisionTimeoutSeconds"),
            passwordMinLength = current.Options.PasswordMinLength, passwordMaxLength = current.Options.PasswordMaxLength,
            userNameMaxLength = rules.UserNameMaxLength, nameMaxLength = rules.NameMaxLength, codeMaxLength = rules.CodeMaxLength });
    }
    /// <summary>
    /// 验证手机号后只注册演示组织普通账号
    /// </summary>
    /// <param name="input">账号密码和短信验证信息</param>
    /// <returns>演示组织注册结果</returns>
    [HttpPost("register"), AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ApiResponse<object>> RegisterAsync(DemoRegisterInput input)
        => ApiResponse<object>.Create(HttpContext, await users.RegisterAsync(input));

    /// <summary>
    /// 公开提交手机号已验证的组织申请
    /// </summary>
    /// <param name="input">申请信息和短信证明</param>
    /// <returns>申请受理结果</returns>
    [HttpPost("organization-applications"), AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ApiResponse<object>> ApplyAsync(OrganizationApplicationInput input)
        => ApiResponse<object>.Create(HttpContext, await applications.SubmitAsync(input));
    /// <summary>
    /// 使用当前组织邮件配置发送本人邮箱验证码
    /// </summary>
    /// <param name="input">目标手机号和用途</param>
    /// <returns>一次性请求标识</returns>
    /// <param name="token">取消令牌。</param>
    [HttpPost("email-code"), EnableRateLimiting("auth")]
    public async Task<ApiResponse<object>> EmailCodeAsync(EmailCodeInput input, CancellationToken token)
        => ApiResponse<object>.Create(HttpContext, await emails.IssueAsync(input.Email, token));
    /// <summary>身份认证：发送手机验证码。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("phone-code"), AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ApiResponse<object>> PhoneCodeAsync(PhoneCodeInput input)
        => ApiResponse<object>.Create(HttpContext, await phones.IssueAsync(input.Phone, input.Purpose));
    /// <summary>
    /// 本人主动切换小程序组织
    /// </summary>
    /// <param name="input">本人有权进入的组织</param>
    /// <returns>新会话</returns>
    [HttpPost("switch-organization")]
    public async Task<ApiResponse<TokenDto>> SwitchOrganizationAsync(SwitchOrganizationInput input)
        => ApiResponse<TokenDto>.Create(HttpContext, await service.SwitchOrganizationAsync(input.OrganizationId));
    /// <summary>身份认证：退出指定组织并刷新会话。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("leave-organization")]
    public async Task<ApiResponse<TokenDto>> LeaveOrganizationAsync(SwitchOrganizationInput input)
        => ApiResponse<TokenDto>.Create(HttpContext, await service.LeaveOrganizationAsync(input.OrganizationId));
    /// <summary>身份认证：为当前账号提交组织申请。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPost("my-organization-applications"), EnableRateLimiting("auth")]
    public async Task<ApiResponse<object>> ApplyExisting(ExistingOrganizationApplicationInput input)
        => ApiResponse<object>.Create(HttpContext, await applications.SubmitForCurrentAsync(input));
    /// <summary>身份认证：读取本人提交的组织申请。</summary>
    /// <returns>操作结果。</returns>
    [HttpGet("my-organization-applications")]
    public async Task<ApiResponse<object>> MyApplications() => ApiResponse<object>.Create(HttpContext, await applications.MineAsync());
    /// <summary>
    /// 微信注册账号设置网页登录账号密码
    /// </summary>
    /// <param name="input">账号密码</param>
    /// <returns>保存结果</returns>
    [HttpPut("credentials")]
    public async Task<ApiResponse<object>> CredentialsAsync(SetCredentialsInput input)
    {
        await service.SetCredentialsAsync(input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 读取本人可编辑资料 不需要用户维护权限
    /// </summary>
    /// <returns>本人资料</returns>
    [HttpGet("profile")]
    public async Task<ApiResponse<PersonalProfileDto>> ProfileAsync() => ApiResponse<PersonalProfileDto>.Create(HttpContext, await profile.GetAsync());
    /// <summary>读取本人小程序模块偏好。</summary>
    [HttpGet("mini-program-preferences")]
    public async Task<ApiResponse<MiniProgramPreferencesDto?>> MiniProgramPreferencesAsync() => ApiResponse<MiniProgramPreferencesDto?>.Create(HttpContext, await profile.GetMiniProgramPreferencesAsync());
    /// <summary>保存本人小程序模块偏好。</summary>
    [HttpPut("mini-program-preferences")]
    public async Task<ApiResponse<object>> SaveMiniProgramPreferencesAsync(MiniProgramPreferencesDto input)
    {
        await profile.SaveMiniProgramPreferencesAsync(input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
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
