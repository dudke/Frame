using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using API.Authentication.Dtos;
using API.Authentication.Entities;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.DataProtection;

namespace API.Authentication.Services;

/// <summary>
/// 手机号登录只使用已确认的账号绑定 不把可编辑的联系号码直接当作登录凭据
/// </summary>
public sealed partial class WechatService
{
    /// <summary>
    /// 是否启用手机号授权登录
    /// </summary>
    public bool PhoneEnabled => Enabled && phones.Enabled;
    /// <summary>
    /// 对手机号做稳定规范化后生成当前小程序的摘要
    /// </summary>
    /// <param name="phone">已验证或账号已保存的手机号</param>
    /// <returns>登录匹配摘要</returns>
    private string PhoneHash(string phone) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(configuration["Wechat:AppId"] + ":phone:" + phone.Trim().Replace("+86", "", StringComparison.Ordinal))));
    /// <summary>
    /// 生成五分钟有效的首次绑定证明 不把微信会话密钥交给客户端
    /// </summary>
    /// <param name="hash">微信身份摘要</param>
    /// <param name="phone">服务端验证手机号</param>
    /// <param name="organizationId">目标组织</param>
    /// <returns>只用于登录后确认的短期证明</returns>
    private string PhoneProof(string hash, string phone, long organizationId) => protection.CreateProtector("Frame.Wechat.PhoneBinding.v1").Protect(
        JsonSerializer.Serialize(new { identity = hash, phone, organizationId, expires = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds() }));
    /// <summary>
    /// 同时验证微信身份和手机号 并且只给唯一有效账号签发原有权限会话
    /// </summary>
    /// <param name="input">两个一次性凭据与组织</param>
    /// <returns>统一令牌或首次账号确认提示</returns>
    public async Task<object> PhoneLoginAsync(WechatPhoneLoginDto input)
    {
        if (!PhoneEnabled) throw new BusinessException("微信手机号登录尚未启用");
        var identityTask = IdentityAsync(input.Code);
        var phoneTask = phones.VerifyAsync(input.PhoneCode);
        await Task.WhenAll(identityTask, phoneTask);
        var hash = await identityTask; var phone = await phoneTask; var phoneHash = PhoneHash(phone);
        return await unit.ExecuteAsync<object>(async () =>
        {
            await unit.LockAsync("wechat-phone:" + phoneHash);
            await unit.LockAsync("wechat:" + hash);
            var binding = await repository.FindAsync(hash);
            var users = await repository.VerifiedUserIdsAsync(phoneHash);
            long? userId = users.Count == 1 ? users[0] : null;
            if (binding is { IsDeleted: false })
            {
                var bound = await identity.AccountAsync(binding.UserId);
                if (bound is not null && PhoneHash(bound.Phone) == phoneHash && users.All(candidate => candidate == bound.Id)) userId = bound.Id;
                else throw new BusinessException("微信与手机号对应账号不一致 请使用账号密码确认");
            }
            if (userId is not long id || binding is not null && binding.UserId != id)
                return new { requiresBinding = true, bindingProof = PhoneProof(hash, phone, input.OrganizationId) };
            await unit.LockAsync("user:" + id);
            var user = await identity.AccountAsync(id) ?? throw new BusinessException("账号或组织不可用", HttpStatusCode.Unauthorized);
            if (PhoneHash(user.Phone) != phoneHash || !await identity.CanLoginAsync(user, input.OrganizationId))
                throw new BusinessException("账号或组织不可用 请使用账号登录", HttpStatusCode.Unauthorized);
            await SavePhoneBindingAsync(binding, hash, id, phoneHash);
            return await auth.LoginVerifiedAsync(user, input.OrganizationId, ClientTypes.MiniProgram, "微信手机号登录");
        }, catalog: true);
    }
    /// <summary>
    /// 当前账号确认微信手机号 首次确认需已有登录态 不自动创建账号或授予组织权限
    /// </summary>
    /// <param name="input">加密证明或用户刚授权的微信凭据</param>
    /// <returns>本人已验证手机号</returns>
    public async Task<object> BindPhoneAsync(WechatPhoneBindDto input)
    {
        if (!PhoneEnabled) throw new BusinessException("微信手机号登录尚未启用");
        string hash, phone;
        var fromLogin = !string.IsNullOrEmpty(input.BindingProof);
        if (fromLogin)
        {
            if (!string.IsNullOrEmpty(input.Code) || !string.IsNullOrEmpty(input.PhoneCode)) throw new BusinessException("手机号授权参数无效");
            try
            {
                using var proof = JsonDocument.Parse(protection.CreateProtector("Frame.Wechat.PhoneBinding.v1").Unprotect(input.BindingProof));
                var root = proof.RootElement;
                if (root.GetProperty("expires").GetInt64() < DateTimeOffset.UtcNow.ToUnixTimeSeconds() || root.GetProperty("organizationId").GetInt64() != current.OrganizationId)
                    throw new BusinessException("手机号授权已过期 请重新授权");
                hash = root.GetProperty("identity").GetString()!; phone = root.GetProperty("phone").GetString()!;
            }
            catch (Exception error) when (error is CryptographicException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
            { throw new BusinessException("手机号授权已失效 请重新授权"); }
        }
        else
        {
            var identityTask = IdentityAsync(input.Code); var phoneTask = phones.VerifyAsync(input.PhoneCode);
            await Task.WhenAll(identityTask, phoneTask); hash = await identityTask; phone = await phoneTask;
        }
        var phoneHash = PhoneHash(phone);
        return await unit.ExecuteAsync<object>(async () =>
        {
            await unit.LockAsync("wechat-phone:" + phoneHash); await unit.LockAsync("wechat:" + hash); await unit.LockAsync("user:" + current.Id);
            var user = await identity.AccountAsync(current.Id) ?? throw new BusinessException("账号不可用");
            if (!await identity.CanLoginAsync(user, current.OrganizationId)) throw new BusinessException("账号或组织不可用");
            if (fromLogin && !string.IsNullOrEmpty(user.Phone) && PhoneHash(user.Phone) != phoneHash)
                throw new BusinessException("授权手机号与账号资料不一致 请在个人资料中确认本人手机号");
            var existingUsers = await repository.VerifiedUserIdsAsync(phoneHash);
            if (existingUsers.Any(id => id != current.Id)) throw new BusinessException("手机号已确认到其他账号 请联系账号管理员处理");
            var binding = await repository.FindAsync(hash);
            if (binding is { IsDeleted: false } && binding.UserId != current.Id) throw new BusinessException("此微信已绑定其他账号");
            if (await repository.SavePhoneAsync(current.Id, phone) != 1) throw new BusinessException("账号不可用");
            await SavePhoneBindingAsync(binding, hash, current.Id, phoneHash);
            return new { phone };
        }, catalog: true);
    }
    /// <summary>
    /// 在身份和手机号事务锁内保存本人验证结果 保留绑定审计
    /// </summary>
    /// <param name="binding">原绑定</param>
    /// <param name="hash">微信身份摘要</param>
    /// <param name="userId">已经验证的账号</param>
    /// <param name="phoneHash">微信手机号摘要</param>
    /// <returns>持久化任务</returns>
    private async Task SavePhoneBindingAsync(WechatBinding? binding, string hash, long userId, string phoneHash)
    {
        if (binding is null) await repository.InsertAsync(new WechatBinding { IdentityHash = hash, UserId = userId, VerifiedPhoneHash = phoneHash, PhoneVerifiedAt = DateTime.UtcNow, CreatedByUserId = userId });
        else
        {
            binding.UserId = userId; binding.VerifiedPhoneHash = phoneHash; binding.PhoneVerifiedAt = DateTime.UtcNow;
            binding.IsDeleted = false; binding.UpdatedAt = DateTime.UtcNow; binding.UpdateByUserId = userId;
            await repository.UpdateAsync(binding);
        }
    }
}
