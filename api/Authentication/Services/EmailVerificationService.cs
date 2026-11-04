using API.Authentication.Entities;
using API.Authentication.Repositories;
using API.Domains.Configuration.Services;
using API.Tools.Common;
using System.Security.Cryptography;
using System.Text;
namespace API.Authentication.Services;
/// <summary>使用当前登录组织默认邮件配置验证本人邮箱 验证码不写入邮件草稿或日志</summary>
public sealed class EmailVerificationService(EmailVerificationRepository repository, MailAdminService mail, CurrentUser current, RegistrationPolicyService policy)
{
    private static string Hash(long id, string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id + ":" + code)));
    /// <summary>邮箱验证：签发并发送验证码。</summary>
    /// <param name="email">电子邮箱。</param>
    /// <param name="token">取消令牌。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> IssueAsync(string email, CancellationToken token)
    {
        await current.UserAsync();
        email = email?.Trim() ?? "";
        if (email.Length == 0 || email.Length > 254 || !ContactFormats.IsEmail(email)) throw new BusinessException("邮箱格式不正确");
        var settings = await policy.GetAsync();
        var seconds = Math.Clamp(settings.EmailCodeLifetimeSeconds,60,1800);
        var cooldown = Math.Clamp(settings.EmailResendSeconds,30,600);
        var code = RandomNumberGenerator.GetInt32(10000).ToString("D4");
        var row = new EmailChallenge { Email = email, Purpose = "profile-email", CreatedByUserId = current.Id, ExpiresAt = DateTime.UtcNow.AddSeconds(seconds) };
        row.CodeHash = Hash(row.Id, code);
        await repository.IssueAsync(row, cooldown);
        await mail.SendVerificationAsync(email, code, seconds, token);
        return new { challengeId = row.Id.ToString(), retryAfterSeconds = cooldown };
    }
    /// <summary>邮箱验证：验证验证码及验证次数。</summary>
    /// <param name="id">标识。</param>
    /// <param name="code">用户提交的四位邮箱验证码。</param>
    /// <param name="email">电子邮箱。</param>
    public async Task VerifyAsync(string? id, string? code, string email)
    {
        if (!long.TryParse(id, out var key) || code is null || code.Length != 4 || code.Any(c => c < '0' || c > '9')
            || !await repository.ConsumeAsync(key, email, "profile-email", current.Id, Hash(key, code), Math.Clamp((await policy.GetAsync()).EmailMaxAttempts, 1, 10)))
            throw new BusinessException("验证码无效或已过期 请重新获取");
    }
}
