using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using API.Tools.Common;
using Microsoft.Extensions.Caching.Memory;

namespace API.Authentication.Services;

/// <summary>
/// 微信手机号服务端验证 应用令牌只保存在服务端并按有效期复用
/// </summary>
/// <param name="configuration">微信凭据及手机号能力开关</param>
/// <param name="clients">关闭敏感地址日志的 HTTP 客户端</param>
/// <param name="cache">请求间应用令牌缓存</param>
public sealed class WechatPhoneService(IConfiguration configuration, IHttpClientFactory clients, IMemoryCache cache)
{
    /// <summary>
    /// 同一进程内串行更新应用令牌
    /// </summary>
    private static readonly SemaphoreSlim TokenGate = new(1, 1);
    /// <summary>
    /// 需在微信后台具备手机号能力并显式启用 不向客户端暴露凭据
    /// </summary>
    public bool Enabled => configuration.GetValue<bool>("Wechat:PhoneLoginEnabled")
        && !string.IsNullOrWhiteSpace(configuration["Wechat:AppId"]) && !string.IsNullOrWhiteSpace(configuration["Wechat:AppSecret"]);
    /// <summary>
    /// 取得微信应用令牌并提前一分钟过期 防止并发重复交换
    /// </summary>
    /// <param name="force">微信明确返回令牌失效时重新交换</param>
    /// <returns>仅服务端使用的令牌</returns>
    private async Task<string> TokenAsync(bool force)
    {
        var appId = configuration["Wechat:AppId"]!;
        var secret = configuration["Wechat:AppSecret"]!;
        var key = "wechat-phone-token:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(appId + ":" + secret)));
        await TokenGate.WaitAsync();
        try
        {
            if (!force && cache.TryGetValue<string>(key, out var found) && !string.IsNullOrEmpty(found)) return found;
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.weixin.qq.com/cgi-bin/stable_token")
            { Content = JsonContent.Create(new { grant_type = "client_credential", appid = appId, secret, force_refresh = force }) };
            using var body = await SendAsync(request);
            if (!body.RootElement.TryGetProperty("access_token", out var token) || token.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(token.GetString())
                || !body.RootElement.TryGetProperty("expires_in", out var expires) || expires.ValueKind != JsonValueKind.Number || !expires.TryGetInt32(out var seconds) || seconds <= 60)
                throw new BusinessException("微信手机号授权暂不可用 请使用账号登录");
            var value = token.GetString()!;
            cache.Set(key, value, TimeSpan.FromSeconds(Math.Min(seconds - 60, 7100)));
            return value;
        }
        finally { TokenGate.Release(); }
    }
    /// <summary>
    /// 隔离外部响应和异常 不把凭据或手机号写入错误日志
    /// </summary>
    /// <param name="request">固定微信服务地址的请求</param>
    /// <returns>已解析的响应 调用方释放</returns>
    private async Task<JsonDocument> SendAsync(HttpRequestMessage request)
    {
        try
        {
            using var client = clients.CreateClient("wechat-identity");
            using var response = await client.SendAsync(request);
            if (!response.IsSuccessStatusCode) throw new BusinessException("微信手机号授权暂不可用 请使用账号登录");
            var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (body.RootElement.ValueKind == JsonValueKind.Object) return body;
            body.Dispose();
            throw new BusinessException("微信手机号验证失败 请重新授权或使用账号登录");
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException)
        { throw new BusinessException("微信手机号验证失败 请重新授权或使用账号登录"); }
    }
    /// <summary>
    /// 只向微信交换手机号代码 校验应用水印 不相信客户端提交的手机号
    /// </summary>
    /// <param name="code">一次性手机号授权凭据</param>
    /// <returns>已验证的大陆手机号</returns>
    public async Task<string> VerifyAsync(string code)
    {
        if (!Enabled) throw new BusinessException("微信手机号登录尚未启用");
        if (string.IsNullOrWhiteSpace(code) || code.Length > 256) throw new BusinessException("请重新授权微信手机号");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var token = await TokenAsync(attempt > 0);
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.weixin.qq.com/wxa/business/getuserphonenumber?access_token=" + Uri.EscapeDataString(token))
            { Content = JsonContent.Create(new { code }) };
            using var body = await SendAsync(request);
            var root = body.RootElement;
            if (root.TryGetProperty("errcode", out var error) && error.ValueKind == JsonValueKind.Number && error.TryGetInt32(out var errorCode) && errorCode != 0)
            {
                if (attempt == 0 && errorCode is 40001 or 40014 or 42001) continue;
                throw new BusinessException("微信手机号验证失败 请重新授权或使用账号登录");
            }
            if (!root.TryGetProperty("phone_info", out var info) || info.ValueKind != JsonValueKind.Object || !info.TryGetProperty("countryCode", out var country) || country.ValueKind != JsonValueKind.String || country.GetString() != "86"
                || !info.TryGetProperty("purePhoneNumber", out var phone) || phone.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(phone.GetString()) || !ContactFormats.IsPhone(phone.GetString())
                || !info.TryGetProperty("watermark", out var watermark) || watermark.ValueKind != JsonValueKind.Object || !watermark.TryGetProperty("appid", out var appId) || appId.ValueKind != JsonValueKind.String || appId.GetString() != configuration["Wechat:AppId"])
                throw new BusinessException("手机号授权信息无效 当前支持大陆手机号");
            return phone.GetString()!;
        }
        throw new BusinessException("微信手机号授权暂不可用 请使用账号登录");
    }
}
