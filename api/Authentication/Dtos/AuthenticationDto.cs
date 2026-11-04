// 页面路由 /login
namespace API.Authentication.Dtos;

/// <summary>客户端实际使用的运行限制，不返回服务端解压及登录锁定等内部参数。</summary>
public sealed record FrameworkSettingsDto(int MaxPageSize, int MaxImportRows, int MaxExportRows, int MaxUploadBytes,
    int MaxTreeNodes, int MaxFilterValues, int MaxFilterLength, int ImportTimeoutSeconds,
    int PasswordMinLength, int PasswordMaxLength, int DashboardDays, int MaxFilterCount)
{
    /// <summary>从当前请求已经应用的配置投影，不改变后端验证规则。</summary>
    public static FrameworkSettingsDto From(API.Tools.Common.FrameworkOptions value) => new(value.MaxPageSize,
        value.MaxImportRows, value.MaxExportRows, value.MaxUploadBytes, value.MaxTreeNodes, value.MaxFilterValues,
        value.MaxFilterLength, value.ImportTimeoutSeconds, value.PasswordMinLength, value.PasswordMaxLength,
        value.DashboardDays, value.MaxFilterCount);
}

/// <summary>
/// 账号密码登录入参
/// </summary>
public sealed class LoginDto
{
    /// <summary>
    /// 登录客户端类型 同端会话独立互斥 默认兼容网页
    /// </summary>
    public string ClientType { get; set; } = "web";
    /// <summary>
    /// 账号密码验证后选择的组织 小程序未指定时由服务端确定
    /// </summary>
    public long? OrganizationId { get; set; }

    /// <summary>
    /// 登录账号
    /// </summary>
    public string UserName { get; set; } = "";
    /// <summary>
    /// 登录密码
    /// </summary>
    public string Password { get; set; } = "";
}

/// <summary>
/// 登录页可选组织 仅包含公开标识与名称
/// </summary>
/// <param name="Id">组织标识</param>
/// <param name="Name">组织名称</param>
/// <param name="Code">组织编码</param>
public sealed record LoginOrganizationOption(long Id, string Name, string Code);

/// <summary>
/// 刷新令牌入参
/// </summary>
public sealed class RefreshDto
{
    /// <summary>
    /// 登录或上次刷新返回的刷新令牌
    /// </summary>
    public string RefreshToken { get; set; } = "";
}

/// <summary>
/// 登录与刷新响应
/// </summary>
/// <param name="AccessToken">JWT 访问令牌</param>
/// <param name="RefreshToken">仅可使用一次的刷新令牌</param>
/// <param name="ExpiresAt">访问令牌到期时间</param>
/// <param name="User">用户公开信息</param>
public sealed record TokenDto(string AccessToken, string RefreshToken, DateTime ExpiresAt, ProfileUserDto User);

/// <summary>
/// 当前用户权限与导航信息
/// </summary>
/// <param name="User">用户公开信息</param>
/// <param name="Permissions">接口与按钮权限编码集合</param>
/// <param name="OrganizationId">登录时选定组织</param>
/// <param name="IsAdministrator">管理员标记</param>
/// <param name="Menus">有权访问的菜单平面集合 根据上级标识构建树</param>
public sealed record ProfileDto(ProfileUserDto User, string[] Permissions, NavigationMenuDto[] Menus, long? OrganizationId, bool IsAdministrator)
{
    /// <summary>
    /// 可在其他受管组织打开的管理页面 不作为当前组织动作权限
    /// </summary>
    public string[] ManagementResources { get; init; } = [];
    /// <summary>
    /// 小程序切换组织开关
    /// </summary>
    public bool AllowAppOrganizationSelection { get; init; }
    /// <summary>
    /// 首次设置网页登录账号密码的提示标记
    /// </summary>
    public bool RequiresCredentials { get; init; }
    /// <summary>
    /// 可选组织及对应权限；当前组织复用顶层 Permissions，不重复传输。
    /// </summary>
    public List<API.Domains.OrganizationManagement.Services.ManagedOrganizationDto> Organizations { get; init; } = [];
}

/// <summary>
/// 管理员重置密码与本人修改密码
/// </summary>
public sealed class PasswordDto
{
    /// <summary>
    /// 新密码
    /// </summary>
    public string Password { get; set; } = "";
    /// <summary>
    /// 本人修改密码时必须填写原密码
    /// </summary>
    public string? CurrentPassword { get; set; }
}

/// <summary>
/// 登录导航只返回页面和目录需要的信息 按钮授权使用独立权限集合
/// </summary>
/// <param name="Id">菜单标识</param>
/// <param name="ParentId">上级标识</param>
/// <param name="Name">菜单名称</param>
/// <param name="Code">功能编码</param>
/// <param name="Path">页面路径</param>
/// <param name="Sort">排序</param>
public sealed record NavigationMenuDto(long Id, long? ParentId, string Name, string Code, string Path, int Sort);

/// <summary>
/// 登录资料仅包含界面展示和偏好标识需要的用户字段
/// </summary>
/// <param name="Id">账号标识</param>
/// <param name="UserName">登录账号</param>
/// <param name="DisplayName">显示名称</param>
public sealed record ProfileUserDto(long Id, string UserName, string DisplayName);

/// <summary>
/// 本人可修改的基础资料 不接受账号权限和组织字段
/// </summary>
public sealed class PersonalProfileDto
{
    /// <summary>
    /// 手机号变更验证码请求标识
    /// </summary>
    public string EmailChallengeId { get; set; } = "";
    /// <summary>邮箱验证码。</summary>
    public string EmailCode { get; set; } = "";
    /// <summary>手机验证请求标识。</summary>
    public string PhoneChallengeId { get; set; } = "";
    /// <summary>
    /// 手机号变更验证码 仅用于写入验证
    /// </summary>
    public string PhoneCode { get; set; } = "";

    /// <summary>
    /// 显示名称
    /// </summary>
    public string DisplayName { get; set; } = "";
    /// <summary>
    /// 手机号
    /// </summary>
    public string Phone { get; set; } = "";
    /// <summary>
    /// 邮箱
    /// </summary>
    public string Email { get; set; } = "";
    /// <summary>
    /// 性别
    /// </summary>
    public string Gender { get; set; } = "";
    /// <summary>
    /// 头像图片数据 空值表示未设置
    /// </summary>
    public string AvatarData { get; set; } = "";
}

/// <summary>
/// 绑定手机号和用途的验证码发送请求
/// </summary>
public sealed class PhoneCodeInput
{
    /// <summary>
    /// 待验证手机号
    /// </summary>
    public string Phone { get; set; } = "";
    /// <summary>
    /// demo-register organization-application 或 profile-phone
    /// </summary>
    public string Purpose { get; set; } = "";
}
/// <summary>
/// 演示组织公开用户注册
/// </summary>
public sealed class DemoRegisterInput
{
    /// <summary>
    /// 全局唯一账号
    /// </summary>
    public string UserName { get; set; } = "";
    /// <summary>
    /// 显示名称
    /// </summary>
    public string DisplayName { get; set; } = "";
    /// <summary>
    /// 注册密码
    /// </summary>
    public string Password { get; set; } = "";
    /// <summary>
    /// 已验证手机号
    /// </summary>
    public string Phone { get; set; } = "";
    /// <summary>
    /// 验证码请求标识
    /// </summary>
    public string ChallengeId { get; set; } = "";
    /// <summary>
    /// 手机验证码
    /// </summary>
    public string Code { get; set; } = "";
}
/// <summary>
/// 小程序本人切换组织
/// </summary>
public sealed class SwitchOrganizationInput
{
    /// <summary>
    /// 本人有有效成员资格的目标组织
    /// </summary>
    public long OrganizationId { get; set; }
}
/// <summary>
/// 微信注册账号首次设置网页登录凭据
/// </summary>
public sealed class SetCredentialsInput
{
    /// <summary>
    /// 用户选择的全局唯一账号
    /// </summary>
    public string UserName { get; set; } = "";
    /// <summary>
    /// 用户选择的新密码
    /// </summary>
    public string Password { get; set; } = "";
}

/// <summary>邮箱验证码发送请求</summary>
public sealed class EmailCodeInput { /// <summary>电子邮箱。</summary>
public string Email { get; set; } = ""; }
