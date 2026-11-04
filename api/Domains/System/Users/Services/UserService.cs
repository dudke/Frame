// 页面路由 /system/users
using API.Authentication.Dtos;
using API.Authentication.Repositories;
using API.Authentication.Services;
using API.Common.Repositories;
using API.Common.Services;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.OrganizationManagement.Services;
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Entities;
using API.Domains.SystemManagement.Repositories;
using API.Tools.Common;
using FluentValidation;
using Mapster;
using Microsoft.AspNetCore.Identity;

namespace API.Domains.SystemManagement.Services;

/// <summary>
/// 用户账号和组织归属统一维护 平台字段与组织状态分开授权
/// </summary>
/// <param name="repository">受组织和数据范围约束的用户仓储</param>
/// <param name="validator">用户字段校验</param>
/// <param name="current">当前身份</param>
/// <param name="unit">主库事务</param>
/// <param name="manager">账号和密码管理</param>
/// <param name="identity">共享身份仓储</param>
/// <param name="configuration">默认组织配置</param>
/// <param name="members">用户组织关系</param>
/// <param name="access">可管理组织</param>
/// <param name="dataPermissions">组织内数据范围</param>
/// <param name="phones">联系方式变更验证</param>
/// <param name="emails">邮箱验证服务。</param>
public sealed class UserService(IRepository<User> repository, IValidator<UserDto> validator, CurrentUser current,
    DatabaseUnitOfWork unit, UserManager<User> manager, IdentityRepository identity, IConfiguration configuration,
    UserMembershipRepository members, OrganizationAccessService access, DataPermissionService dataPermissions, PhoneVerificationService phones, EmailVerificationService emails)
    : BaseService<User, UserDto>(repository, validator, current, unit)
{
    /// <summary>
    /// 共享账号新增和组织归属变更使用同一主库事务锁
    /// </summary>
    protected override string TransactionLockKey => "management:shared-accounts";
    /// <summary>
    /// 头像不用于查询和工作簿 平台字段不向普通组织身份公开
    /// </summary>
    /// <param name="name">字段名称</param>
    /// <returns>是否公开</returns>
    protected override bool ExposesField(string name) => !new[] { "AvatarData", "OrganizationIds", "PhoneChallengeId", "PhoneCode", "EmailChallengeId", "EmailCode" }.Contains(name, StringComparer.OrdinalIgnoreCase)
        && (Current.IsAdministrator || !new[] { "IsAdministrator", "AllowMultipleSessions", "Enabled" }.Contains(name, StringComparer.OrdinalIgnoreCase));
    /// <summary>
    /// 列表不传输头像正文 编辑详情按需加载
    /// </summary>
    /// <param name="input">当前组织查询</param>
    /// <returns>组织内用户列表</returns>
    public override async Task<PageResponse<UserDto>> PageAsync(PageQuery input)
    {
        var page = await base.PageAsync(input);
        foreach (var item in page.Items) item.AvatarData = null;
        return page;
    }
    /// <summary>
    /// 输出当前组织归属 并移除普通组织身份不可见的平台字段
    /// </summary>
    /// <param name="items">已授权用户资料</param>
    /// <returns>补齐任务</returns>
    protected override async Task EnrichAsync(IReadOnlyList<UserDto> items)
    {
        if (items.Count == 0) return;
        var links = (await members.ReadAsync(items.Select(x => x.Id).ToArray(), Current.OrganizationId)).ToDictionary(x => x.UserId);
        var codes = await members.ReferenceCodesAsync(links.Values.Where(x => x.DepartmentId.HasValue).Select(x => x.DepartmentId!.Value).Distinct().ToArray(),
            links.Values.Where(x => x.PositionId.HasValue).Select(x => x.PositionId!.Value).Distinct().ToArray(), Current.OrganizationId);
        foreach (var item in items)
        {
            if (!Current.IsAdministrator) { item.IsAdministrator = null; item.AllowMultipleSessions = null; item.Enabled = null; }
            item.OrganizationIds = [Current.OrganizationId];
            if (links.TryGetValue(item.Id, out var member))
            {
                item.DepartmentId = member.DepartmentId; item.PositionId = member.PositionId;
                item.DepartmentCode = member.DepartmentId is long department ? codes.Departments.GetValueOrDefault(department) : null;
                item.PositionCode = member.PositionId is long position ? codes.Positions.GetValueOrDefault(position) : null;
                item.MembershipEnabled = member.Enabled;
            }
        }
    }
    /// <summary>
    /// 规范账号和姓名后执行公共校验 所有新建入口共用
    /// </summary>
    /// <param name="input">新增资料</param>
    /// <returns>创建结果</returns>
    protected override Task<UserDto> CreateCoreAsync(UserDto input)
    {
        input.UserName = input.UserName?.Trim() ?? "";
        input.DisplayName = input.DisplayName?.Trim() ?? "";
        return base.CreateCoreAsync(input);
    }
    /// <summary>
    /// 新建账号后默认加入所选组织 并按身份裁剪响应
    /// </summary>
    /// <param name="input">账号及组织资料</param>
    /// <returns>创建结果</returns>
    public override async Task<UserDto> CreateAsync(UserDto input)
    {
        var result = await base.CreateAsync(input);
        await EnrichAsync([result]);
        result.OrganizationIds = input.OrganizationIds ?? [Current.OrganizationId];
        return result;
    }
    /// <summary>
    /// 编辑账号和当前组织资料 不接收其他组织信息
    /// </summary>
    /// <param name="id">当前组织用户</param>
    /// <param name="input">可编辑资料</param>
    /// <returns>编辑结果</returns>
    public override async Task<UserDto> UpdateAsync(long id, UserDto input)
    {
        var result = await base.UpdateAsync(id, input);
        await EnrichAsync([result]);
        return result;
    }
    /// <summary>
    /// 写入前锁定账号 防止密码和基础资料更新相互覆盖
    /// </summary>
    /// <param name="id">账号标识</param>
    /// <returns>加锁任务</returns>
    protected override Task BeforeReadForWriteAsync(long id) => Unit.LockAsync("user:" + id);
    /// <summary>
    /// 校验账号全局唯一和平台字段 并保存当前组织的成员资料
    /// </summary>
    /// <param name="entity">账号实体</param>
    /// <param name="input">账号及当前组织资料</param>
    /// <param name="creating">是否新建账号</param>
    /// <returns>校验任务</returns>
    protected override async Task BeforeSaveAsync(User entity, UserDto input, bool creating)
    {
        await Current.RequireAsync(creating ? "users:create" : "users:update");
        entity.UserName = input.UserName.Trim();
        entity.Phone = input.Phone?.Trim() ?? ""; entity.Email = input.Email?.Trim() ?? "";
        entity.OrganizationId = null;
        AvatarImages.Validate(input.AvatarData ?? "");
        var existing = creating ? null : await FindAsync(entity.Id);
        if ((!creating && entity.Phone != existing!.Phone) || creating && entity.Phone.Length > 0)
        {
            if (entity.Phone.Length == 0) throw new BusinessException("手机号不能直接清空 请验证新手机号");
            await phones.VerifyAsync(input.PhoneChallengeId, input.PhoneCode, entity.Phone, "profile-phone");
            entity.PhoneVerified = true;
            if (!creating) await identity.ClearPhoneBindingsAsync(entity.Id);
        }
        else entity.PhoneVerified = existing?.PhoneVerified ?? false;
        if (creating ? entity.Email.Length > 0 : entity.Email != existing!.Email)
        {
            if (entity.Email.Length == 0) throw new BusinessException("邮箱不能直接清空，请验证新邮箱");
            await emails.VerifyAsync(input.EmailChallengeId, input.EmailCode, entity.Email);
        }
        entity.RequiresCredentials = existing?.RequiresCredentials ?? false;
        entity.AvatarData = string.IsNullOrEmpty(input.AvatarData) ? existing?.AvatarData : input.AvatarData;
        if (!Current.IsAdministrator)
        {
            if (input.IsAdministrator is not null || input.AllowMultipleSessions is not null || existing?.IsAdministrator == true)
                throw new BusinessException("没有维护平台账号设置的权限", HttpStatusCode.Forbidden);
            entity.IsAdministrator = existing?.IsAdministrator ?? false;
            entity.AllowMultipleSessions = existing?.AllowMultipleSessions ?? false;
            entity.Enabled = existing?.Enabled ?? true;
        }
        if (creating)
        {
            if (await identity.UserNameReservedAsync(manager.NormalizeName(entity.UserName)!))
                throw new BusinessException("登录账号已存在 请添加已有用户", HttpStatusCode.Conflict);
            await TargetsAsync(input);
        }
        else
        {
            if (input.OrganizationIds is { Length: > 0 } && (input.OrganizationIds.Length != 1 || input.OrganizationIds[0] != Current.OrganizationId))
                throw new BusinessException("编辑只能维护当前组织关系");
            if (input.Password is not null) throw new BusinessException("修改密码请使用独立密码接口");
            if (existing!.UserName != entity.UserName) throw new BusinessException("登录账号创建后不可修改");
            if (entity.Id == Current.Id && (existing.IsAdministrator != entity.IsAdministrator || !entity.Enabled))
                throw new BusinessException("不能禁用自己或修改自己的管理员标记");
            if (!entity.Enabled || existing.IsAdministrator != entity.IsAdministrator || existing.AllowMultipleSessions && !entity.AllowMultipleSessions)
                await identity.RevokeSessionsAsync(entity.Id);
            await SaveMembershipAsync(entity, input, Current.OrganizationId, false);
        }
        if (entity.IsAdministrator && existing is not { IsAdministrator: true })
        {
            var organization = await identity.OrganizationAsync(Current.OrganizationId);
            if (organization?.Code != configuration["Bootstrap:DefaultOrganizationCode"])
                throw new BusinessException("平台管理员身份只能在默认组织中授予", HttpStatusCode.Forbidden);
        }
    }
    /// <summary>
    /// 组织选项必须具备创建权限 多组织批量归属仅由平台管理员操作
    /// </summary>
    /// <param name="input">所选组织</param>
    /// <returns>已授权组织标识</returns>
    private async Task<long[]> TargetsAsync(UserDto input)
    {
        var ids = input.OrganizationIds ?? [Current.OrganizationId];
        if (ids.Length == 0 || ids.Length > Current.Options.MaxTreeNodes || ids.Any(x => x <= 0) || ids.Distinct().Count() != ids.Length)
            throw new BusinessException("请选择有效组织");
        if (!Current.IsAdministrator && (ids.Length != 1 || ids[0] != Current.OrganizationId))
            throw new BusinessException("请在选定组织中操作", HttpStatusCode.Forbidden);
        var allowed = await access.OptionsAsync("global");
        if (ids.Any(id => !allowed.Any(x => x.Id == id && (Current.IsAdministrator || x.Permissions.Contains("users:create")))))
            throw new BusinessException("没有所选组织的用户新增权限", HttpStatusCode.Forbidden);
        if (ids.Any(x => x != Current.OrganizationId) && (input.DepartmentId.HasValue || input.PositionId.HasValue || input.DepartmentCode is not null || input.PositionCode is not null))
            throw new BusinessException("跨组织新增请先留空部门岗位 加入后按组织设置");
        return ids;
    }
    /// <summary>
    /// Identity 创建账号与全部成员关系共用主库事务 防止出现孤立账号
    /// </summary>
    /// <param name="entity">新账号</param>
    /// <param name="input">账号与所选组织</param>
    /// <returns>保存任务</returns>
    protected override async Task PersistCreateAsync(User entity, UserDto input)
    {
        if (string.IsNullOrWhiteSpace(input.Password)) throw new BusinessException("新建用户必须提供初始密码");
        AuthService.ValidatePassword(input.Password, Current.Options);
        AuthService.Ensure(await manager.CreateAsync(entity, input.Password));
        foreach (var id in await TargetsAsync(input)) await SaveMembershipAsync(entity, input, id, true);
    }
    /// <summary>
    /// 校验部门岗位和本人保护 只修改指定组织关系
    /// </summary>
    /// <param name="account">已校验账号</param>
    /// <param name="input">组织字段</param>
    /// <param name="organizationId">已授权组织</param>
    /// <param name="joining">是否明确加入组织</param>
    /// <returns>保存任务</returns>
    private async Task SaveMembershipAsync(User account, UserDto input, long organizationId, bool joining)
    {
        var previous = await members.FindAsync(account.Id, organizationId);
        if (!joining && previous is not { IsDeleted: false }) throw new BusinessException("用户不属于当前组织");
        if (joining && previous is { IsDeleted: false }) throw new BusinessException("该用户已加入此组织");
        if (organizationId == Current.OrganizationId) await members.ValidateReferencesAsync(input, organizationId);
        var member = previous is null ? new OrganizationMember { UserId = account.Id, UserName = account.UserName,
            OrganizationId = organizationId, CreatedByUserId = Current.Id } : previous.Adapt<OrganizationMember>();
        member.IsDeleted = false; member.DepartmentId = input.DepartmentId; member.PositionId = input.PositionId;
        member.Enabled = input.MembershipEnabled ?? (joining ? true : previous?.Enabled ?? true);
        if (account.Id == Current.Id && !member.Enabled)
            throw new BusinessException("不能禁用当前登录用户");
        if (organizationId == Current.OrganizationId) await dataPermissions.EnsureUserTargetAsync(member, previous);
        member.UpdatedAt = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc); member.UpdateByUserId = Current.Id;
        await members.SaveAsync(member, previous is null);
        if (!member.Enabled)
            await identity.RevokeOrganizationSessionsAsync(account.Id, organizationId);
    }
    /// <summary>
    /// 将已有账号加入选定组织 不修改其密码或基础资料
    /// </summary>
    /// <param name="input">完整账号与所选组织</param>
    /// <returns>加入任务</returns>
    public Task AddExistingAsync(UserDto input) => Unit.ExecuteAsync(async () =>
    {
        await Current.RequireAsync("users:create");
        if (string.IsNullOrWhiteSpace(input.UserName) || input.UserName.Length > 100) throw new BusinessException("请填写完整账号");
        var account = await identity.FindUserAsync(manager.NormalizeName(input.UserName.Trim())!);
        if (account is not { Enabled: true }) throw new BusinessException("账号不可用或不存在");
        if (!Current.IsAdministrator && account.IsAdministrator) throw new BusinessException("没有维护平台账号设置的权限", HttpStatusCode.Forbidden);
        foreach (var id in await TargetsAsync(input)) await SaveMembershipAsync(account, input, id, true);
        return true;
    }, TransactionLockKey, catalog: true);
    /// <summary>
    /// 仅移除当前组织关系 保留全局账号及个人数据
    /// </summary>
    /// <param name="id">当前组织用户</param>
    /// <returns>移出任务</returns>
    public Task RemoveMembershipAsync(long id) => Unit.ExecuteAsync(async () =>
    {
        await Current.RequireAsync("users:delete");
        await BeforeReadForWriteAsync(id);
        var account = await FindAsync(id);
        if (account.Id == Current.Id) throw new BusinessException("不能移出当前登录用户");
        var member = await members.FindAsync(id, Current.OrganizationId);
        if (member is not { IsDeleted: false }) throw new BusinessException("用户不属于当前组织");
        member.IsDeleted = true; member.UpdatedAt = DateTime.UtcNow; member.UpdateByUserId = Current.Id;
        await members.SaveAsync(member, false);
        await identity.RevokeOrganizationSessionsAsync(id, Current.OrganizationId);
        return true;
    }, TransactionLockKey, catalog: true);
    /// <summary>
    /// 平台管理员显式删除全局账号 组织管理员仅移除当前组织成员关系
    /// </summary>
    /// <param name="id">当前组织用户标识</param>
    /// <returns>删除任务</returns>
    public override Task DeleteAsync(long id) => Current.IsAdministrator ? base.DeleteAsync(id) : RemoveMembershipAsync(id);
    /// <summary>
    /// 全局账号删除仅允许平台管理员操作
    /// </summary>
    /// <param name="entity">已授权用户</param>
    /// <returns>删除检查任务</returns>
    protected override async Task BeforeDeleteAsync(User entity)
    {
        if (!Current.IsAdministrator) throw new BusinessException("全局账号只能由平台管理员删除", HttpStatusCode.Forbidden);
        if (entity.Id == Current.Id) throw new BusinessException("不能删除当前登录账号");
        await identity.RevokeSessionsAsync(entity.Id);
    }
    /// <summary>
    /// 全局密码重置仅允许平台管理员 组织管理员使用本人修改密码流程
    /// </summary>
    /// <param name="id">当前组织用户</param>
    /// <param name="input">新密码</param>
    /// <returns>重置任务</returns>
    public async Task ResetPasswordAsync(long id, PasswordDto input)
    {
        await Current.RequireAsync("users:reset-password");
        if (!Current.IsAdministrator) throw new BusinessException("共享账号密码只能由平台管理员重置", HttpStatusCode.Forbidden);
        AuthService.ValidatePassword(input.Password, Current.Options);
        await Unit.ExecuteAsync(async () =>
        {
            await BeforeReadForWriteAsync(id);
            var account = await FindAsync(id);
            AuthService.Ensure(await manager.ResetPasswordAsync(account, await manager.GeneratePasswordResetTokenAsync(account), input.Password));
            account.AccessFailedCount = 0; account.LockoutEnd = null;
            await Repository.UpdateAsync(account);
            await identity.RevokeSessionsAsync(id);
            return true;
        }, TransactionLockKey, catalog: true);
    }
}
