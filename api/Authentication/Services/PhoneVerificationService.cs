using API.Authentication.Entities;
using API.Authentication.Repositories;
using API.Tools.Common;
using System.Security.Cryptography;
using System.Text;
namespace API.Authentication.Services;
/// <summary>
/// 手机验证码绑定手机号 用途 操作人和有效期 默认验证码仅用于开发短信模式
/// </summary>
/// <param name="repository">验证码仓储</param>
/// <param name="sms">短信发送边界</param>
/// <param name="configuration">验证码规则</param>
/// <param name="http">当前操作人</param>
public sealed class PhoneVerificationService(PhoneVerificationRepository repository, SmsService sms, IConfiguration configuration, IHttpContextAccessor http)
{
    /// <summary>
    /// 根据请求标识计算验证码摘要
    /// </summary>
    /// <param name="id">验证请求标识</param>
    /// <param name="code">短信验证码</param>
    /// <returns>固定长度摘要</returns>
    private static string Hash(long id, string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id + ":" + code)));
    /// <summary>
    /// 发送限定用途的验证码 不向客户端回传验证码
    /// </summary>
    /// <param name="phone">目标手机号</param>
    /// <param name="purpose">注册或手机号变更用途</param>
    /// <returns>请求标识及重发间隔</returns>
    public async Task<object> IssueAsync(string phone, string purpose)
    {
        phone = phone.Trim();
        if (!ContactFormats.IsPhone(phone) || phone.Length == 0) throw new BusinessException("手机号格式不正确");
        if (purpose is not ("demo-register" or "organization-application" or "profile-phone")) throw new BusinessException("验证码用途无效");
        var actor = CurrentUser.ActorId(http.HttpContext);
        if (purpose == "profile-phone" && actor is null) throw new BusinessException("请先登录", HttpStatusCode.Unauthorized);
        var value = configuration["Sms:DevelopmentCode"] ?? "1234";
        var seconds = Math.Clamp(configuration.GetValue("Sms:CodeLifetimeSeconds", 300), 60, 1800);
        var cooldown = Math.Clamp(configuration.GetValue("Sms:ResendSeconds", 60), 1, 600);
        var row = new PhoneChallenge { Phone = phone, Purpose = purpose, CreatedByUserId = actor, ExpiresAt = DateTime.UtcNow.AddSeconds(seconds) };
        row.CodeHash = Hash(row.Id, value);
        await repository.IssueAsync(row, cooldown);
        await sms.SendAsync(phone, "验证码：" + value + "，请在 " + seconds + " 秒内使用。", "code:" + row.Id);
        return new { challengeId = row.Id.ToString(), retryAfterSeconds = cooldown, simulated = configuration["Sms:Mode"] == "Development" };
    }
    /// <summary>
    /// 一次性验证 不允许跨手机号 跨用途或跨操作人复用
    /// </summary>
    /// <param name="id">请求标识</param>
    /// <param name="code">验证码</param>
    /// <param name="phone">目标手机号</param>
    /// <param name="purpose">业务用途</param>
    /// <returns>校验任务</returns>
    public async Task VerifyAsync(string? id, string? code, string phone, string purpose)
    {
        if (!long.TryParse(id, out var key) || string.IsNullOrEmpty(code) || code.Length > 20
            || !await repository.ConsumeAsync(key, phone, purpose, CurrentUser.ActorId(http.HttpContext), Hash(key, code),
                Math.Clamp(configuration.GetValue("Sms:MaxAttempts", 5), 1, 20))) throw new BusinessException("验证码无效或已过期 请重新获取");
    }
}
