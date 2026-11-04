using API.Authentication.Services;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Repositories;
using API.Tools.Common;
namespace API.Domains.Configuration.Services;
/// <summary>
/// 平台注册策略每请求读取 不把安全边界缓存到客户端
/// </summary>
/// <param name="repository">平台配置仓储</param>
/// <param name="configuration">部署默认值</param>
/// <param name="current">平台身份</param>
public sealed class RegistrationPolicyService(RegistrationPolicyRepository repository, IConfiguration configuration, CurrentUser current)
{
    /// <summary>
    /// 读取已保存策略或部署默认值
    /// </summary>
    /// <returns>注册策略</returns>
    public async Task<RegistrationPolicy> GetAsync() => await repository.GetAsync()
        ?? new RegistrationPolicy { EmailCodeLifetimeSeconds = Math.Clamp(configuration.GetValue("EmailVerification:CodeLifetimeSeconds", 300),60,1800), EmailResendSeconds = Math.Clamp(configuration.GetValue("EmailVerification:ResendSeconds",60),30,600), EmailMaxAttempts = Math.Clamp(configuration.GetValue("EmailVerification:MaxAttempts",5),1,10), DemoRegistrationEnabled = configuration.GetValue("Registration:DemoUserEnabled", true),
            OrganizationApplicationsEnabled = configuration.GetValue("Registration:OrganizationApplicationsEnabled", true),
            MiniProgramRegistrationEnabled = configuration.GetValue("Registration:MiniProgramEnabled", true), PublicWebUrl = configuration["Registration:PublicWebUrl"] ?? "" };
    /// <summary>
    /// 只保存非敏感业务开关 不接受客户端记录标识和审计字段
    /// </summary>
    /// <param name="demo">演示组织注册</param>
    /// <param name="applications">组织申请</param>
    /// <param name="mini">微信注册</param>
    /// <param name="url">网站网址</param>
    /// <returns>保存任务</returns>
    /// <param name="emailLifetime">邮箱验证码有效期秒数。</param>
    /// <param name="emailResend">邮箱验证码重发间隔秒数。</param>
    /// <param name="emailAttempts">邮箱验证码最大验证次数。</param>
    public async Task SaveAsync(bool demo, bool applications, bool mini, string url, int emailLifetime = 300, int emailResend = 60, int emailAttempts = 5)
    {
        if (!current.IsAdministrator) throw new BusinessException("仅平台管理员可操作", HttpStatusCode.Forbidden);
        if (url.Length > 500 || !Uri.TryCreate(url, UriKind.Absolute, out var address) || address.Scheme is not ("http" or "https")) throw new BusinessException("请输入有效的网站网址");
        if (emailLifetime is <60 or >1800 || emailResend is <30 or >600 || emailAttempts is <1 or >10) throw new BusinessException("邮箱验证码配置超出范围");
        await repository.SaveAsync(new RegistrationPolicy { EmailCodeLifetimeSeconds = emailLifetime, EmailResendSeconds = emailResend, EmailMaxAttempts = emailAttempts, DemoRegistrationEnabled = demo, OrganizationApplicationsEnabled = applications,
            MiniProgramRegistrationEnabled = mini, PublicWebUrl = url.Trim() }, current.Id);
    }
}
