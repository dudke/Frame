using API.Infrastructure;
// 登录认证与身份 业务规则
using API.Dtos;
using API.Entities;
using API.Repositories;
using FluentValidation;
using Mapster;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using API.Tools.Common;

namespace API.Services;
/// <summary>
/// 认证服务 Identity 管理密码与锁定 会话控制 JWT 和令牌轮换
/// </summary>
/// <param name="manager">Identity 用户管理器</param>
/// <param name="sessions">会话仓储</param>
/// <param name="tokens">刷新令牌仓储</param>
/// <param name="logs">登录日志仓储</param>
/// <param name="identity">认证查询仓储</param>
/// <param name="unit">事务边界</param>
/// <param name="configuration">认证配置</param>
/// <param name="http">HTTP 上下文</param>
/// <param name="current">当前用户</param>
/// <param name="organization">组织上下文</param>
/// <param name="options">框架配置</param>
/// <param name="loginValidator">登录参数验证器</param>
/// <param name="refreshValidator">刷新参数验证器</param>
public sealed class AuthService(UserManager<User> manager, IRepository<AuthSession> sessions, IRepository<RefreshToken> tokens, IRepository<LoginLog> logs,
    IdentityRepository identity, DatabaseUnitOfWork unit, IConfiguration configuration,
    IHttpContextAccessor http, CurrentUser current, OrganizationContext organization, FrameworkOptions options, IValidator<LoginDto> loginValidator, IValidator<RefreshDto> refreshValidator)
{
    #region 登录与退出
    /// <summary>
    /// 校验登录 写入登录日志 并签发独立会话
    /// </summary>
    /// <param name="input">登录入参</param>
    /// <returns>令牌与用户公开信息</returns>
    public async Task<TokenDto> LoginAsync(LoginDto input)
    {
        var user = await AuthenticateAsync(input);
        if (input.OrganizationId is not long id || !await identity.CanLoginAsync(user, id)) throw new BusinessException("请选择有效的所属组织");
        var selected = await identity.OrganizationAsync(id) ?? throw new BusinessException("组织不可用", 401);
        var stamp = user.SecurityStamp;
        organization.Establish(id, user.IsAdministrator, selected.DatabaseName);
        http.HttpContext!.Items["AuditUserId"] = user.Id;
        http.HttpContext.Items["AuditUserName"] = user.UserName;
        return await unit.ExecuteAsync(async () =>
        {
            await unit.LockAsync("user:" + user.Id);
            user = await identity.AccountAsync(user.Id) ?? throw new BusinessException("账号不可用", 401);
            if (!user.Enabled || user.SecurityStamp != stamp || !await identity.CanLoginAsync(user, id)) throw new BusinessException("账号或组织不可用", 401);
            await logs.InsertAsync(new LoginLog { UserId = user.Id, UserName = user.UserName, OrganizationId = id,
                CreatedByUserId = user.Id, ClientIp = RequestClient.Ip(http.HttpContext), UserAgent = RequestClient.UserAgent(http.HttpContext), TraceId = http.HttpContext?.TraceIdentifier ?? "", IsSuccess = true, Reason = "登录成功" });
            var session = new AuthSession { UserId = user.Id, OrganizationId = id, ExpiresAt = DateTime.UtcNow.AddDays(configuration.GetValue<int>("Jwt:RefreshDays")) };
            await sessions.InsertAsync(session);
            return await IssueAsync(user, session);
        }, catalog: true);
    }
    /// <summary>
    /// 验证密码后提供组织选项 不签发登录令牌 不提供运行中切换接口
    /// </summary>
    /// <param name="input">账号密码</param>
    /// <returns>允许登录的组织</returns>
    public async Task<OrganizationDto[]> LoginOrganizationsAsync(LoginDto input)
        => (await identity.LoginOrganizationsAsync(await AuthenticateAsync(input))).Adapt<OrganizationDto[]>();
    /// <summary>
    /// 统一验证账号密码 并发失败计数在事务中串行更新
    /// </summary>
    /// <param name="input">账号密码</param>
    /// <returns>已验证账号</returns>
    private async Task<User> AuthenticateAsync(LoginDto input)
    {
        await loginValidator.ValidateAndThrowAsync(input);
        var result = await unit.ExecuteAsync(async () =>
        {
            var user = await manager.FindByNameAsync(input.UserName.Trim());
            if (user is not null)
            {
                await unit.LockAsync("user:" + user.Id);
                user = await identity.AccountAsync(user.Id);
            }
            string? error = null;
            if (user is null || !user.Enabled) error = "账号或密码错误";
            else if (await manager.IsLockedOutAsync(user)) error = "账号暂时锁定 请稍后重试";
            else if (!await manager.CheckPasswordAsync(user, input.Password))
            {
                Ensure(await manager.AccessFailedAsync(user));
                error = "账号或密码错误";
            }
            if (error is not null) await identity.WriteLoginAsync(new LoginLog { UserId = user?.Id, UserName = input.UserName.Trim(),
                OrganizationId = null, ClientIp = RequestClient.Ip(http.HttpContext), UserAgent = RequestClient.UserAgent(http.HttpContext), TraceId = http.HttpContext?.TraceIdentifier ?? "", Reason = error });
            else Ensure(await manager.ResetAccessFailedCountAsync(user!));
            return (User: user, Error: error);
        }, "login:" + input.UserName.Trim().ToUpperInvariant(), catalog: true);
        if (result.Error is not null) throw new BusinessException(result.Error, 401);
        return result.User!;
    }
    /// <summary>
    /// 轮换刷新令牌 重放旧令牌将撤销整个会话
    /// </summary>
    /// <param name="input">刷新入参</param>
    /// <returns>全新的访问令牌和刷新令牌</returns>
    public async Task<TokenDto> RefreshAsync(RefreshDto input)
    {
        await refreshValidator.ValidateAndThrowAsync(input);
        var hash = Hash(input.RefreshToken);
        var found = await identity.FindRefreshAsync(hash);
        if (found is null) throw new BusinessException("刷新令牌无效", 401);
        var result = await unit.ExecuteAsync(async () =>
        {
            var token = await identity.FindRefreshAsync(hash);
            var session = await identity.SessionAsync(found.SessionId);
            if (token is null || session is null || session.ExpiresAt <= DateTime.UtcNow || token.ExpiresAt <= DateTime.UtcNow) return (TokenDto?)null;
            var account = await identity.AccountAsync(session.UserId);
            if (account is null || !account.Enabled || session.OrganizationId is not long org || !await identity.CanLoginAsync(account, org)) return null;
            var selected = await identity.OrganizationAsync(org);
            if (selected is null) return null;
            organization.Establish(org, account.IsAdministrator, selected.DatabaseName);
            if (token.ConsumedAt.HasValue)
            {
                // 必须提交撤销后再返回错误 不能抛异常导致事务回滚
                await sessions.SoftDeleteAsync(session);
                return null;
            }
            await unit.LockAsync("user:" + session.UserId);
            // 等待用户锁期间可能发生密码重置或禁用 必须重新读取会话
            session = await identity.SessionAsync(found.SessionId);
            if (session is null || session.ExpiresAt <= DateTime.UtcNow) return null;
            var user = await identity.AccountAsync(session.UserId);
            if (user is null || !user.Enabled || user.LockoutEnd > DateTime.UtcNow) return null;
            http.HttpContext!.Items["AuditUserId"] = user.Id;
            http.HttpContext.Items["AuditUserName"] = user.UserName;
            token.ConsumedAt = DateTime.UtcNow;
            await tokens.UpdateAsync(token);
            return await IssueAsync(user, session);
        }, "session:" + found.SessionId, catalog: true);
        return result ?? throw new BusinessException("刷新令牌失效或已使用 请重新登录", 401);
    }
    /// <summary>
    /// 退出当前会话 对应访问令牌立即失效
    /// </summary>
    /// <returns>撤销任务</returns>
    public async Task LogoutAsync()
    {
        var sessionId = long.Parse(http.HttpContext!.User.FindFirstValue("sid")!);
        await unit.ExecuteAsync(async () =>
        {
            var session = await sessions.GetAsync(sessionId);
            if (session is not null && session.UserId == current.Id) await sessions.SoftDeleteAsync(session);
            return true;
        }, "session:" + sessionId, catalog: true);
    }
    /// <summary>
    /// 本人修改密码 撤销全部会话
    /// </summary>
    /// <param name="input">新旧密码</param>
    /// <returns>修改任务</returns>
    public async Task ChangePasswordAsync(PasswordDto input)
    {
        ValidatePassword(input.Password, options);
        if (string.IsNullOrWhiteSpace(input.CurrentPassword) || input.CurrentPassword.Length > options.PasswordMaxLength) throw new BusinessException("请填写原密码");
        await unit.ExecuteAsync(async () =>
        {
            await unit.LockAsync("user:" + current.Id);
            var user = await identity.AccountAsync(current.Id) ?? throw new BusinessException("账号不可用", 401);
            var result = await manager.ChangePasswordAsync(user, input.CurrentPassword, input.Password);
            Ensure(result);
            await identity.RevokeSessionsAsync(current.Id);
            return true;
        }, catalog: true);
    }
    #endregion

    #region 令牌签发
    /// <summary>
    /// 为会话生成令牌 数据库仅保存刷新令牌摘要
    /// </summary>
    /// <param name="user">用户</param>
    /// <param name="session">登录会话</param>
    /// <returns>访问与刷新令牌</returns>
    private async Task<TokenDto> IssueAsync(User user, AuthSession session)
    {
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(configuration.GetValue<int>("Jwt:AccessMinutes"));
        if (expires > session.ExpiresAt) expires = session.ExpiresAt;
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()), new Claim(ClaimTypes.Name, user.UserName),
            new Claim("org", session.OrganizationId!.Value.ToString()), new Claim("sid", session.Id.ToString()), new Claim("stamp", user.SecurityStamp),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!)), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(configuration["Jwt:Issuer"], configuration["Jwt:Audience"], claims, now, expires, credentials);
        var refresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        await tokens.InsertAsync(new RefreshToken { OrganizationId = session.OrganizationId, SessionId = session.Id, TokenHash = Hash(refresh), ExpiresAt = session.ExpiresAt });
        return new(new JwtSecurityTokenHandler().WriteToken(jwt), refresh, expires, user.Adapt<UserDto>());
    }
    /// <summary>
    /// 计算刷新令牌摘要
    /// </summary>
    /// <param name="value">高熵令牌原文</param>
    /// <returns>摘要文本</returns>
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    /// <summary>
    /// 限制密码长度 算法强度由 Identity 校验
    /// </summary>
    /// <param name="password">待设置密码</param>
    /// <param name="options">密码限制</param>
    public static void ValidatePassword(string password, FrameworkOptions options)
    {
        if (string.IsNullOrWhiteSpace(password) || (password.Length < options.PasswordMinLength || password.Length > options.PasswordMaxLength)) throw new BusinessException($"密码长度必须为 {options.PasswordMinLength} 至 {options.PasswordMaxLength} 字符");
    }
    /// <summary>
    /// 将 Identity 验证结果转换为业务错误
    /// </summary>
    /// <param name="result">Identity 操作结果</param>
    public static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new BusinessException("账号或密码不符合要求 " + string.Join(" ", result.Errors.Select(x => x.Description)));
    }
    #endregion
}
