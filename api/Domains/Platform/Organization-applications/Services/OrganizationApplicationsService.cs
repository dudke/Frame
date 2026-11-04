using API.Authentication.Services;
using API.Authentication.Repositories;
using API.Domains.Configuration.Services;
using API.Domains.Platform.Dtos;
using API.Domains.Platform.Entities;
using API.Domains.Platform.Repositories;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.DataProtection;
namespace API.Domains.Platform.Services;
/// <summary>
/// 手机验证后先申请 仅平台管理员审核通过才创建组织和组织内全权限账号
/// </summary>
/// <param name="repository">申请仓储</param>
/// <param name="identity">身份目录</param>
/// <param name="phones">手机验证</param>
/// <param name="accounts">账号创建</param>
/// <param name="organizations">组织建库仓储</param>
/// <param name="policy">注册策略</param>
/// <param name="sms">模拟短信边界</param>
/// <param name="current">平台身份</param>
/// <param name="configuration">部署配置</param>
/// <param name="rules">格式限制</param>
/// <param name="protection">审核初始凭据保护</param>
public sealed class OrganizationApplicationsService(OrganizationApplicationsRepository repository, IdentityRepository identity,
    PhoneVerificationService phones, PublicRegistrationService accounts, OrganizationRepository organizations,
    RegistrationPolicyService policy, SmsService sms, CurrentUser current, IConfiguration configuration, ValidationOptions rules, IDataProtectionProvider protection)
{
    /// <summary>
    /// 验证手机号并提交申请 不同步创建账号或组织库
    /// </summary>
    /// <param name="input">申请资料</param>
    /// <returns>申请标识与状态</returns>
    public Task<object> SubmitAsync(OrganizationApplicationInput input) => SubmitCoreAsync(input, null);
    /// <summary>组织申请：读取本人提交的申请。</summary>
    /// <returns>操作结果。</returns>
    public Task<object> MineAsync() => repository.MineAsync(current.Id);
    /// <summary>组织申请：为当前账号提交组织申请。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> SubmitForCurrentAsync(ExistingOrganizationApplicationInput input)
    {
        var user = await current.UserAsync();
        return await SubmitCoreAsync(new OrganizationApplicationInput { OrganizationName = input.OrganizationName, OrganizationCode = input.OrganizationCode,
            UserName = user.UserName, DisplayName = user.DisplayName, Phone = input.Phone, ChallengeId = input.ChallengeId, Code = input.Code }, user);
    }
    private async Task<object> SubmitCoreAsync(OrganizationApplicationInput input, User? existingAccount)
    {
        if (!(await policy.GetAsync()).OrganizationApplicationsEnabled) throw new BusinessException("组织申请尚未开放");
        var code = input.OrganizationCode.Trim().ToLowerInvariant(); var name = input.UserName.Trim();
        if (!rules.IsOrganizationCodeAllowed(code) || name.Length == 0 || !rules.IsUserNameAllowed(name) || name.Length > rules.UserNameMaxLength
            || input.OrganizationName.Trim().Length == 0 || input.OrganizationName.Length > rules.NameMaxLength
            || input.DisplayName.Trim().Length == 0 || input.DisplayName.Length > rules.NameMaxLength) throw new BusinessException("组织或申请账号格式无效");
        if (await identity.OrganizationCodeReservedAsync(code)) throw new BusinessException("组织编码已存在，请更换后提交");
        if (existingAccount == null && await identity.UserNameReservedAsync(name.ToUpperInvariant())) throw new BusinessException("申请账号已存在，请更换后提交");
        await phones.VerifyAsync(input.ChallengeId, input.Code, input.Phone.Trim(), "organization-application");
        var row = new OrganizationApplication { OrganizationName = input.OrganizationName.Trim(), OrganizationCode = code,
            UserName = name, DisplayName = input.DisplayName.Trim(), Phone = input.Phone.Trim(), TargetOrganizationId = new Organization().Id,
            OwnerUserId = existingAccount?.Id ?? new User().Id, ExistingAccount = existingAccount != null, CreatedByUserId = existingAccount?.Id };
        await repository.InsertAsync(row);
        return new { id = row.Id.ToString(), status = row.Status };
    }
    /// <summary>
    /// 平台管理员分页查看主库申请
    /// </summary>
    /// <param name="query">标准分页查询</param>
    /// <returns>申请列表</returns>
    public Task<object> PageAsync(PageQuery query) { RequirePlatform(); return repository.PageAsync(query, current.Options); }
    /// <summary>
    /// 平台身份保护 不依赖普通组织授予的按钮绕过
    /// </summary>
    private void RequirePlatform() { if (!current.IsAdministrator) throw new BusinessException("仅平台管理员可操作", HttpStatusCode.Forbidden); }
    /// <summary>
    /// 审核可重试 根据预留组织标识恢复已完成的建库 不重复发送通知
    /// </summary>
    /// <param name="id">申请</param>
    /// <param name="input">审核结果</param>
    /// <returns>审核状态和短信状态</returns>
    public async Task<object> ReviewAsync(long id, OrganizationApplicationReview input)
    {
        RequirePlatform();
        using var lease = await repository.LockAsync(id);
        try
        {
            var row = await repository.GetAsync(id);
            if (row.Status == "rejected") throw new BusinessException("申请已驳回");
            if (!input.Approve)
            {
                if (row.Status is "approved" or "processing") throw new BusinessException("已通过或正在创建的申请不能驳回");
                row.Status = "rejected"; row.ReviewNote = input.Note; row.ReviewedAt = DateTime.UtcNow; row.ReviewedBy = current.Id;
                await repository.SaveAsync(row); return new { status = row.Status, smsStatus = row.SmsStatus };
            }
            var settings = await policy.GetAsync();
            if (!Uri.TryCreate(settings.PublicWebUrl, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https")) throw new BusinessException("请先配置注册通知中的网站网址");
            var protector = protection.CreateProtector("Frame.OrganizationApplication.Password.v1");
            if (!row.ExistingAccount && row.ProtectedInitialPassword.Length == 0)
            {
                row.ProtectedInitialPassword = protector.Protect(configuration["Registration:InitialPassword"] ?? "123456");
                await repository.SaveAsync(row);
            }
            var password = row.ExistingAccount ? "" : protector.Unprotect(row.ProtectedInitialPassword);
            if (row.Status != "approved")
            {
                row.Status = "processing"; row.ReviewNote = input.Note; row.ReviewedBy = current.Id; await repository.SaveAsync(row);
                try
                {
                    var existing = await identity.OrganizationAsync(row.TargetOrganizationId);
                    if (existing is null)
                    {
                        var owner = row.ExistingAccount ? await identity.AccountAsync(row.OwnerUserId) ?? throw new BusinessException("账号不可用") : await accounts.NewUserAsync(row.UserName, row.DisplayName, password);
                        if (!owner.Enabled) throw new BusinessException("账号不可用");
                        if (!row.ExistingAccount) { owner.Id = row.OwnerUserId; owner.Phone = row.Phone; owner.PhoneVerified = true; owner.IsAdministrator = false; }
                        else row.UserName = owner.UserName;
                        var org = new Organization { Id = row.TargetOrganizationId, Name = row.OrganizationName, Code = row.OrganizationCode, CreatedByUserId = owner.Id };
                        await organizations.CreateAsync(org, owner, API.Common.Services.DatabaseSeeder.CreateMenus(org.Id));
                    }
                    row.Status = "approved"; row.ReviewedAt = DateTime.UtcNow; await repository.SaveAsync(row);
                }
                catch { row.Status = "failed"; await repository.SaveAsync(row); throw; }
            }
            row.SmsStatus = await sms.SendAsync(row.Phone, row.ExistingAccount
                ? "组织申请已通过。网址：" + settings.PublicWebUrl + "，请使用已有账号登录，个人数据无需搬迁。"
                : "组织申请已通过。网址：" + settings.PublicWebUrl + "，账号：" + row.UserName + "，初始密码：" + password + "。登录后请修改密码。", "organization-approved:" + row.Id);
            await repository.SaveAsync(row);
            return new { status = row.Status, smsStatus = row.SmsStatus };
        }
        finally { await lease.Ado.GetScalarAsync("SELECT pg_advisory_unlock(@id)", new { id }); }
    }
}
