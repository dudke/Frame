using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using API.Authentication.Dtos;
using API.Authentication.Entities;
using API.Authentication.Repositories;
using API.Common.Repositories;
using API.Infrastructure;
using API.Tools.Common;

namespace API.Authentication.Services;

/// <summary>
/// 微信身份交换 绑定与登录 不自动创建具有组织权限的账号
/// </summary>
/// <param name="configuration">服务端微信凭据</param>
/// <param name="clients">外部 HTTP 客户端</param>
/// <param name="repository">绑定仓储</param>
/// <param name="identity">账号查询</param>
/// <param name="auth">统一会话签发</param>
/// <param name="current">认证账号</param>
/// <param name="unit">主库事务</param>
/// <param name="phones">微信手机号验证</param>
/// <param name="protection">首次绑定短期证明保护</param>
/// <param name="publicRegistration">微信用户注册演示组织</param>
public sealed partial class WechatService(IConfiguration configuration, IHttpClientFactory clients, WechatRepository repository,
    IdentityRepository identity, AuthService auth, CurrentUser current, DatabaseUnitOfWork unit, WechatPhoneService phones, IDataProtectionProvider protection, PublicRegistrationService publicRegistration)
{
    /// <summary>
    /// 是否配置了微信登录 不回传密钥
    /// </summary>
    public bool Enabled => !string.IsNullOrWhiteSpace(configuration["Wechat:AppId"]) && !string.IsNullOrWhiteSpace(configuration["Wechat:AppSecret"]);
    /// <summary>
    /// 交换一次性微信凭据 只保留身份摘要
    /// </summary>
    /// <param name="code">微信临时凭据</param>
    /// <returns>小程序内的身份摘要</returns>
    private async Task<string> IdentityAsync(string code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 256) throw new BusinessException("微信凭据无效 请重新授权");
        if (!Enabled) throw new BusinessException("微信登录尚未配置");
        var appId = configuration["Wechat:AppId"]!;
        var url = "https://api.weixin.qq.com/sns/jscode2session?appid=" + Uri.EscapeDataString(appId)
            + "&secret=" + Uri.EscapeDataString(configuration["Wechat:AppSecret"]!)
            + "&js_code=" + Uri.EscapeDataString(code) + "&grant_type=authorization_code";
        using var client = clients.CreateClient("wechat-identity");
        using var response = await ExchangeAsync(client, url);
        if (!response.IsSuccessStatusCode) throw new BusinessException("微信服务暂时不可用 请重试");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        if (!body.RootElement.TryGetProperty("openid", out var openId) || string.IsNullOrWhiteSpace(openId.GetString()))
            throw new BusinessException("微信凭据无效 请重新授权");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(appId + ":" + openId.GetString())));
    }
    /// <summary>
    /// 隔离外部异常 避免含密钥的请求地址进入错误日志
    /// </summary>
    /// <param name="client">微信客户端</param>
    /// <param name="url">仅服务端使用的交换地址</param>
    /// <returns>微信响应</returns>
    private static async Task<HttpResponseMessage> ExchangeAsync(HttpClient client, string url)
    {
        try { return await client.GetAsync(url); }
        catch (HttpRequestException) { throw new BusinessException("微信服务暂时不可用 请重试"); }
        catch (TaskCanceledException) { throw new BusinessException("微信服务请求超时 请重试"); }
    }
    /// <summary>
    /// 微信身份对应后台账号后执行统一登录
    /// </summary>
    /// <param name="input">微信凭据与目标组织</param>
    /// <returns>未绑定标记或统一令牌</returns>
    public async Task<object> LoginAsync(WechatDto input)
    {
        try
        {
            var hash = await IdentityAsync(input.Code);
            return await unit.ExecuteAsync<object>(async () =>
            {
                await unit.LockAsync("wechat:" + hash);
                var binding = await repository.FindAsync(hash);
                if (binding is null || binding.IsDeleted) return new { requiresBinding = true };
                var user = await identity.AccountAsync(binding.UserId) ?? throw new BusinessException("账号不可用", HttpStatusCode.Unauthorized);
                return await auth.LoginVerifiedAsync(user, await auth.MiniOrganizationAsync(user, input.OrganizationId), ClientTypes.MiniProgram, "微信登录");
            }, catalog: true);
        }
        catch (BusinessException failure)
        {
            await auth.RecordFailedClientLoginAsync(input.OrganizationId, ClientTypes.MiniProgram, "微信登录", failure.Message);
            throw;
        }
    }
    /// <summary>
    /// 当前已登录账号绑定微信 不允许抢占他人绑定
    /// </summary>
    /// <param name="input">新的微信凭据</param>
    /// <returns>绑定任务</returns>
    public async Task BindAsync(WechatDto input)
    {
        var hash = await IdentityAsync(input.Code);
        await unit.ExecuteAsync(async () =>
        {
            await unit.LockAsync("wechat:" + hash);
            var binding = await repository.FindAsync(hash);
            if (binding is not null && !binding.IsDeleted && binding.UserId != current.Id) throw new BusinessException("此微信已绑定其他账号");
            if (binding is null) await repository.InsertAsync(new WechatBinding { IdentityHash = hash, UserId = current.Id, CreatedByUserId = current.Id });
            else
            {
                if (binding.UserId != current.Id || binding.IsDeleted) { binding.VerifiedPhoneHash = ""; binding.PhoneVerifiedAt = null; }
                binding.UserId = current.Id;
                binding.IsDeleted = false;
                binding.UpdatedAt = DateTime.UtcNow;
                binding.UpdateByUserId = current.Id;
                await repository.UpdateAsync(binding);
            }
            return true;
        }, catalog: true);
    }
    /// <summary>
    /// 当前微信解绑 保留历史并撤销该账号会话
    /// </summary>
    /// <param name="input">微信临时凭据</param>
    /// <returns>解绑任务</returns>
    public async Task UnbindAsync(WechatDto input)
    {
        var hash = await IdentityAsync(input.Code);
        await unit.ExecuteAsync(async () =>
        {
            await unit.LockAsync("wechat:" + hash);
            var binding = await repository.FindAsync(hash);
            if (binding is null || binding.IsDeleted || binding.UserId != current.Id) throw new BusinessException("未找到本人的微信绑定");
            await unit.LockAsync("user:" + current.Id);
            binding.IsDeleted = true;
            binding.UpdatedAt = DateTime.UtcNow;
            binding.UpdateByUserId = current.Id;
            await repository.UpdateAsync(binding);
            await identity.RevokeSessionsAsync(current.Id);
            return true;
        }, catalog: true);
    }
    /// <summary>
    /// 查询本人是否具有微信绑定
    /// </summary>
    /// <returns>绑定存在状态</returns>
    public Task<bool> BoundAsync() => repository.ExistsAsync(current.Id);
}
