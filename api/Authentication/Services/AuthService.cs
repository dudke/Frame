// 页面路由 /login
using API.Authentication.Dtos;
using API.Authentication.Entities;
using API.Authentication.Repositories;
using API.Common.Repositories;
using API.Common.Services;
using API.Domains.Logs.Entities;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
// 登录认证与身份 业务规则
using FluentValidation;
using Mapster;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using API.Tools.Common;

namespace API.Authentication.Services;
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
/// <param name="hub">会话状态推送</param>
/// <param name="logger">推送失败日志</param>
public sealed class AuthService(UserManager<User> manager, IRepository<AuthSession> sessions, IRepository<RefreshToken> tokens, IRepository<LoginLog> logs,
    IdentityRepository identity, DatabaseUnitOfWork unit, IConfiguration configuration,
    IHttpContextAccessor http, CurrentUser current, OrganizationContext organization, FrameworkOptions options, IValidator<LoginDto> loginValidator, IValidator<RefreshDto> refreshValidator,
    IHubContext<NotificationHub> hub, ILogger<AuthService> logger)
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
        if (input.OrganizationId is not long id) throw new BusinessException("请选择有效的所属组织");
        try { return await LoginVerifiedAsync(user, id, input.ClientType); }
        catch (BusinessException failure)
        {
            await RecordFailedClientLoginAsync(id, input.ClientType, "密码登录", failure.Message, user.UserName, user.Id);
            throw;
        }
    }
    /// <summary>
    /// 已验证微信身份复用账号状态检查和统一会话签发
    /// </summary>
    /// <param name="user">服务端查得的绑定账号</param>
    /// <param name="id">目标组织</param>
    /// <param name="clientType">客户端会话分组</param>
    /// <param name="loginMethod">登录方式</param>
    /// <returns>令牌与用户公开信息</returns>
    internal async Task<TokenDto> LoginVerifiedAsync(User user, long id, string clientType, string loginMethod = "密码登录")
    {
        if (clientType is not (ClientTypes.Web or ClientTypes.MiniProgram)) throw new BusinessException("客户端类型无效");
        var stamp = user.SecurityStamp;
        List<long> revoked = [];
        var result = await unit.ExecuteAsync(async () =>
        {
            await unit.LockAsync("user:" + user.Id);
            user = await identity.AccountAsync(user.Id) ?? throw new BusinessException("账号不可用", HttpStatusCode.Unauthorized);
            if (!user.Enabled || user.SecurityStamp != stamp || user.LockoutEnd > DateTime.UtcNow) throw new BusinessException("账号或组织不可用", HttpStatusCode.Unauthorized);
            var selected = await identity.LoginOrganizationAsync(user, id) ?? throw new BusinessException("请选择有效的所属组织");
            organization.Establish(id, user.IsAdministrator, selected.DatabaseName);
            http.HttpContext!.Items["AuditUserId"] = user.Id;
            http.HttpContext.Items["AuditUserName"] = user.UserName;
            var loginLog = new LoginLog { ClientType = clientType, LoginMethod = loginMethod, UserId = user.Id, UserName = user.UserName, OrganizationId = id,
                CreatedByUserId = user.Id, ClientIp = RequestClient.Ip(http.HttpContext), UserAgent = RequestClient.UserAgent(http.HttpContext), TraceId = http.HttpContext?.TraceIdentifier ?? "", IsSuccess = true, Reason = "登录成功" };
            if (!user.AllowMultipleSessions)
            {
                revoked = await identity.ActiveSessionIdsAsync(user.Id, clientType: clientType);
                await identity.RevokeSessionsAsync(user.Id, clientType);
            }
            var session = new AuthSession { ClientType = clientType, UserId = user.Id, OrganizationId = id, ExpiresAt = DateTime.UtcNow.AddDays(configuration.GetValue<int>("Jwt:RefreshDays")) };
            await sessions.InsertAsync(session);
            loginLog.SessionId = session.Id;
            await logs.InsertAsync(loginLog);
            return await IssueAsync(user, session);
        }, catalog: true);
        await NotifyRevokedAsync(revoked);
        return result;
    }
    /// <summary>
    /// 预加载可选组织 不验证账号密码 不签发令牌
    /// </summary>
    /// <returns>允许登录的组织</returns>
    public Task<List<LoginOrganizationOption>> LoginOrganizationsAsync()
        => identity.LoginOrganizationsAsync(configuration["Bootstrap:DefaultOrganizationCode"] ?? "demo");
    /// <summary>
    /// 统一验证账号密码 并发失败计数在事务中串行更新
    /// </summary>
    /// <param name="input">账号密码</param>
    /// <returns>已验证账号</returns>
    private async Task<User> AuthenticateAsync(LoginDto input)
    {
        await loginValidator.ValidateAndThrowAsync(input);
        http.HttpContext!.Items[ClientTypes.ContextKey] = input.ClientType;
        var result = await unit.ExecuteAsync(async () =>
        {
            // 先查询默认主库账号表 确定平台管理员身份 再验证密码与组织资格
            var user = await identity.FindUserAsync(manager.NormalizeName(input.UserName.Trim())!);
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
            if (error is not null)
            {
                var selected = input.OrganizationId is long selectedId ? await identity.OrganizationAsync(selectedId) : null;
                await identity.WriteLoginAsync(new LoginLog { ClientType = input.ClientType, UserId = user?.Id, UserName = input.UserName.Trim(),
                    OrganizationId = selected is { Enabled: true } ? selected.Id : null, ClientIp = RequestClient.Ip(http.HttpContext),
                    UserAgent = RequestClient.UserAgent(http.HttpContext), TraceId = http.HttpContext?.TraceIdentifier ?? "", Reason = error });
            }
            else Ensure(await manager.ResetAccessFailedCountAsync(user!));
            return (User: user, Error: error);
        }, "login:" + input.UserName.Trim().ToUpperInvariant(), catalog: true);
        if (result.Error is not null) throw new BusinessException(result.Error, HttpStatusCode.Unauthorized);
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
        if (found is null) throw new BusinessException("刷新令牌无效", HttpStatusCode.Unauthorized);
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
                await identity.RevokeSessionAsync(session.Id, session.UserId, session.UserId);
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
        return result ?? throw new BusinessException("刷新令牌失效或已使用 请重新登录", HttpStatusCode.Unauthorized);
    }
    /// <summary>
    /// 退出当前会话 对应访问令牌立即失效
    /// </summary>
    /// <param name="input">当前设备持有的刷新凭据</param>
    /// <returns>撤销任务</returns>
    public async Task LogoutAsync(RefreshDto input)
    {
        await refreshValidator.ValidateAndThrowAsync(input);
        var token = await identity.FindRefreshAsync(Hash(input.RefreshToken));
        if (token is null) return;
        await unit.ExecuteAsync(async () =>
        {
            var session = await identity.SessionAsync(token.SessionId);
            if (session is null) return true;
            await unit.LockAsync("user:" + session.UserId);
            await identity.RevokeSessionAsync(session.Id, session.UserId, session.UserId);
            return true;
        }, "session:" + token.SessionId, catalog: true);
        await NotifyRevokedAsync([token.SessionId]);
    }

    /// <summary>
    /// 已提交撤销后通知旧页面 推送失败不回滚登录结果
    /// </summary>
    /// <param name="ids">已撤销会话</param>
    /// <returns>通知任务</returns>
    private async Task NotifyRevokedAsync(IReadOnlyList<long> ids)
    {
        if (ids.Count == 0) return;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await hub.Clients.Groups(ids.Select(NotificationHub.SessionGroup).ToArray()).SendAsync("sessionRevoked", timeout.Token).WaitAsync(timeout.Token);
        }
        catch (Exception error) { logger.LogWarning(error, "会话撤销推送失败 后续请求仍会校验会话状态"); }
    }
    /// <summary>
    /// 本人修改密码 撤销全部会话
    /// </summary>
    /// <param name="input">新旧密码</param>
    /// <returns>修改任务</returns>
    public async Task ChangePasswordAsync(PasswordDto input)
    {
        ValidatePassword(input.Password, options);
        if (string.IsNullOrWhiteSpace(input.CurrentPassword) || input.CurrentPassword.Length > 200) throw new BusinessException("请填写原密码");
        await unit.ExecuteAsync(async () =>
        {
            await unit.LockAsync("user:" + current.Id);
            var user = await identity.AccountAsync(current.Id) ?? throw new BusinessException("账号不可用", HttpStatusCode.Unauthorized);
            var result = await manager.ChangePasswordAsync(user, input.CurrentPassword, input.Password);
            Ensure(result);
            await identity.RevokeSessionsAsync(current.Id);
            return true;
        }, catalog: true);
    }
    #endregion


    /// <summary>
    /// 记录已识别客户端的登录失败 不建立组织权限上下文
    /// </summary>
    /// <param name="organizationId">请求选择的组织</param>
    /// <param name="clientType">客户端类型</param>
    /// <param name="loginMethod">认证方式</param>
    /// <param name="reason">失败原因</param>
    /// <param name="userName">经过验证的账号或微信占位标识</param>
    /// <param name="userId">经过验证的账号标识</param>
    /// <returns>失败记录任务</returns>
    internal async Task RecordFailedClientLoginAsync(long organizationId, string clientType, string loginMethod, string reason, string userName = "wechat", long? userId = null)
    {
        try
        {
            await unit.ExecuteAsync(async () =>
            {
                var selected = await identity.OrganizationAsync(organizationId);
                await identity.WriteLoginAsync(new LoginLog { OrganizationId = selected is { Enabled: true } ? selected.Id : null,
                    ClientType = clientType, LoginMethod = loginMethod, UserName = userName, UserId = userId,
                    ClientIp = RequestClient.Ip(http.HttpContext), UserAgent = RequestClient.UserAgent(http.HttpContext),
                    TraceId = http.HttpContext?.TraceIdentifier ?? "", Reason = reason[..Math.Min(reason.Length, 200)] });
                return true;
            }, catalog: true);
        }
        catch (Exception failure) { logger.LogWarning(failure, "客户端登录失败日志写入失败"); }
    }
    #region 令牌签发
    /// <summary>
    /// 为会话生成令牌 数据库仅保存刷新令牌摘要
    /// </summary>
    /// <param name="user">用户</param>
    /// <param name="session">登录会话</param>
    /// <returns>访问与刷新令牌</returns>
    private async Task<TokenDto> IssueAsync(User user, AuthSession session)
    {
        http.HttpContext!.Items[ClientTypes.ContextKey] = session.ClientType;
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(configuration.GetValue<int>("Jwt:AccessMinutes"));
        if (expires > session.ExpiresAt) expires = session.ExpiresAt;
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()), new Claim(ClaimTypes.Name, user.UserName),
            new Claim(ClientTypes.Claim, session.ClientType), new Claim("org", session.OrganizationId!.Value.ToString()), new Claim("sid", session.Id.ToString()), new Claim("stamp", user.SecurityStamp),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!)), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(configuration["Jwt:Issuer"], configuration["Jwt:Audience"], claims, now, expires, credentials);
        var refresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        await tokens.InsertAsync(new RefreshToken { OrganizationId = session.OrganizationId, SessionId = session.Id, TokenHash = Hash(refresh), ExpiresAt = session.ExpiresAt });
        return new(new JwtSecurityTokenHandler().WriteToken(jwt), refresh, expires, new ProfileUserDto(user.Id, user.UserName, user.DisplayName));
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
        if (string.IsNullOrWhiteSpace(password) || (password.Length < options.PasswordMinLength || password.Length > options.PasswordMaxLength)) throw new BusinessException("密码长度必须为 {0} 至 {1} 字符", HttpStatusCode.BadRequest, options.PasswordMinLength, options.PasswordMaxLength);
    }
    /// <summary>
    /// 将 Identity 验证结果转换为业务错误
    /// </summary>
    /// <param name="result">Identity 操作结果</param>
    public static void Ensure(IdentityResult result)
    {
        if (result.Succeeded) return;
        var key = "identity." + result.Errors.FirstOrDefault()?.Code;
        throw new BusinessException(ApiMessages.Key(key) is null ? "账号或密码不符合要求" : key);
    }
    #endregion
}
