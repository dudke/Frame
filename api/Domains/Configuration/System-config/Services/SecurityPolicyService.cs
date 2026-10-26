// 页面路由 /configuration/system-config
using API.Authentication.Services;
using API.Common.Repositories;
using API.Domains.Configuration.Dtos;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Repositories;
using API.Domains.SystemManagement.Entities;
using API.Tools.Common;
using Microsoft.AspNetCore.Identity;
namespace API.Domains.Configuration.Services;
/// <summary>
/// 平台账号策略 每个请求读取主库策略并形成独立 Identity 参数
/// </summary>
/// <param name="repository">平台策略仓储</param>
/// <param name="current">当前账号</param>
/// <param name="unit">主库事务边界</param>
/// <param name="configuration">启动默认规则</param>
/// <param name="options">请求内规则</param>
public sealed class SecurityPolicyService(SecurityPolicyRepository repository, CurrentUser current,
    DatabaseUnitOfWork unit, IConfiguration configuration, FrameworkOptions options)
{
    /// <summary>
    /// 当前请求的平台策略快照键
    /// </summary>
    public const string ItemKey = "frame:security-policy";
    /// <summary>
    /// 在业务处理前应用共享账号策略 不改变其他请求的对象
    /// </summary>
    /// <param name="http">当前请求</param>
    /// <returns>加载任务</returns>
    public async Task ApplyAsync(HttpContext http)
    {
        var saved = BaseRepository<SecurityPolicy>.NormalizeUtc(http.Items.TryGetValue(ItemKey, out var validated) ? validated as SecurityPolicy : await repository.GetAsync());
        var policy = saved ?? Defaults();
        http.Response.Headers["X-Security-Policy-Version"] = saved is null ? "0" : (saved.UpdatedAt ?? saved.CreatedAt).Ticks.ToString();
        http.Items[ItemKey] = policy;
        options.PasswordMinLength = policy.PasswordMinLength;
        options.PasswordMaxLength = policy.PasswordMaxLength;
        options.LockoutAttempts = policy.LockoutAttempts;
        options.LockoutMinutes = policy.LockoutMinutes;
    }
    /// <summary>
    /// 接纳本次认证查询同步读取的策略 避免再次访问主库
    /// </summary>
    /// <param name="http">当前请求</param>
    /// <param name="policy">认证查询取得的策略</param>
    public static void UseValidatedSnapshot(HttpContext http, SecurityPolicy? policy)
        => http.Items[ItemKey] = policy is { Id: > 0 } ? policy : null;
    /// <summary>
    /// 平台管理员读取账号策略
    /// </summary>
    /// <returns>平台策略</returns>
    public async Task<SecurityPolicy> GetAsync()
    {
        EnsureAdministrator();
        return await repository.GetAsync() ?? Defaults();
    }
    /// <summary>
    /// 保存平台策略 下次认证或改密请求使用新规则
    /// </summary>
    /// <param name="input">平台策略参数</param>
    /// <returns>保存任务</returns>
    public Task SaveAsync(SecurityPolicyInput input)
    {
        EnsureAdministrator();
        if (input.PasswordMinLength is < 6 or > 200 || input.PasswordMaxLength is < 6 or > 200
            || input.PasswordMinLength > input.PasswordMaxLength || input.LockoutAttempts is < 1 or > 100
            || input.LockoutMinutes is < 1 or > 1440) throw new BusinessException("账号安全策略无效 请检查密码长度和锁定范围");
        return unit.ExecuteAsync(async () =>
        {
            await repository.SaveAsync(new SecurityPolicy { PasswordMinLength = input.PasswordMinLength,
                PasswordMaxLength = input.PasswordMaxLength, LockoutAttempts = input.LockoutAttempts, LockoutMinutes = input.LockoutMinutes,
                RequireDigit = input.RequireDigit, RequireUppercase = input.RequireUppercase, RequireLowercase = input.RequireLowercase,
                RequireNonAlphanumeric = input.RequireNonAlphanumeric, CreatedByUserId = current.Id });
            return true;
        }, "platform-security-policy", catalog: true);
    }
    /// <summary>
    /// 为请求创建 Identity 独立选项 避免修改框架共享配置对象
    /// </summary>
    /// <param name="defaults">框架启动选项</param>
    /// <param name="policy">当前请求策略</param>
    /// <returns>独立 Identity 选项</returns>
    public static IdentityOptions CreateIdentityOptions(IdentityOptions defaults, SecurityPolicy? policy) => new()
    {
        ClaimsIdentity = defaults.ClaimsIdentity, User = defaults.User, SignIn = defaults.SignIn,
        Stores = defaults.Stores, Tokens = defaults.Tokens,
        Password = new PasswordOptions { RequiredLength = policy?.PasswordMinLength ?? defaults.Password.RequiredLength,
            RequiredUniqueChars = defaults.Password.RequiredUniqueChars,
            RequireDigit = policy?.RequireDigit ?? defaults.Password.RequireDigit,
            RequireUppercase = policy?.RequireUppercase ?? defaults.Password.RequireUppercase,
            RequireLowercase = policy?.RequireLowercase ?? defaults.Password.RequireLowercase,
            RequireNonAlphanumeric = policy?.RequireNonAlphanumeric ?? defaults.Password.RequireNonAlphanumeric },
        Lockout = new LockoutOptions { AllowedForNewUsers = defaults.Lockout.AllowedForNewUsers,
            MaxFailedAccessAttempts = policy?.LockoutAttempts ?? defaults.Lockout.MaxFailedAccessAttempts,
            DefaultLockoutTimeSpan = policy is null ? defaults.Lockout.DefaultLockoutTimeSpan : TimeSpan.FromMinutes(policy.LockoutMinutes) }
    };
    /// <summary>
    /// 没有保存策略时采用启动配置 不向主库写入虚拟默认行
    /// </summary>
    /// <returns>平台默认策略</returns>
    private SecurityPolicy Defaults() => new() { PasswordMinLength = configuration.GetValue<int>("Framework:PasswordMinLength"),
        PasswordMaxLength = configuration.GetValue<int>("Framework:PasswordMaxLength"), LockoutAttempts = configuration.GetValue<int>("Framework:LockoutAttempts"),
        LockoutMinutes = configuration.GetValue<int>("Framework:LockoutMinutes"), RequireDigit = configuration.GetValue<bool>("Identity:RequireDigit"),
        RequireUppercase = configuration.GetValue<bool>("Identity:RequireUppercase"), RequireLowercase = configuration.GetValue<bool>("Identity:RequireLowercase"),
        RequireNonAlphanumeric = configuration.GetValue<bool>("Identity:RequireNonAlphanumeric") };
    /// <summary>
    /// 共享账号策略只能由平台管理员维护
    /// </summary>
    private void EnsureAdministrator()
    {
        if (!current.IsAdministrator) throw new BusinessException("仅平台管理员可以维护共享账号策略", HttpStatusCode.Forbidden);
    }
}
