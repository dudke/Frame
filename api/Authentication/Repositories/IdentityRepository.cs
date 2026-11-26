// 页面路由 /login
using API.Authentication.Dtos;
using API.Authentication.Entities;
using API.Authentication.Services;
using API.Domains.Configuration.Entities;
using API.Common.Repositories;
using API.Domains.Logs.Entities;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
// 登录认证与身份 持久化边界
using API.Infrastructure;
using SqlSugar;
namespace API.Authentication.Repositories;
public sealed record SharedParticipant(string Id, string UserName, string Name, string[] Organizations);
/// <summary>
/// 身份认证专用仓储 匿名认证只开放精确账号和令牌查找 授权关系遵守组织边界
/// </summary>
/// <param name="connections">主库与组织库连接</param>
/// <param name="http">审计上下文</param>
public sealed class IdentityRepository(DatabaseConnections connections, IHttpContextAccessor http)
{
    /// <summary>按账号搜索本人所属组织内的有效用户，平台管理员可搜索全部组织。</summary>
    public async Task<List<SharedParticipant>> SearchSharedParticipantsAsync(long actor, bool administrator, string keyword, bool exact = false)
    {
        var name = (keyword ?? "").Trim().ToUpperInvariant();
        if (name.Length == 0 || name.Length > 100) return [];
        var organizations = administrator ? null : await db.Queryable<OrganizationMember>().InnerJoin<Organization>((m, o) => m.OrganizationId == o.Id)
            .Where((m, o) => m.UserId == actor && !m.IsDeleted && m.Enabled && !o.IsDeleted && o.Enabled && o.IsReady)
            .Select((m, o) => o.Id).ToListAsync();
        if (organizations is { Count: 0 }) return [];
        var query = db.Queryable<User>().Where(x => !x.IsDeleted && x.Enabled && x.Id != actor)
            .WhereIF(exact, x => x.NormalizedUserName == name).WhereIF(!exact, x => x.NormalizedUserName.Contains(name));
        if (organizations != null) query = query.Where(x => SqlFunc.Subqueryable<OrganizationMember>().Where(m => m.UserId == x.Id && !m.IsDeleted && m.Enabled && m.OrganizationId != null && organizations.Contains(m.OrganizationId.Value)).Any());
        var users = await query.OrderBy(x => x.UserName).Select(x => new User { Id = x.Id, UserName = x.UserName, DisplayName = x.DisplayName }).Take(30).ToListAsync();
        var ids = users.Select(x => x.Id).ToArray();
        if (ids.Length == 0) return [];
        var memberships = await db.Queryable<OrganizationMember>().InnerJoin<Organization>((m, o) => m.OrganizationId == o.Id)
            .Where((m, o) => ids.Contains(m.UserId) && !m.IsDeleted && m.Enabled && !o.IsDeleted && o.Enabled && o.IsReady)
            .WhereIF(organizations != null, (m, o) => organizations!.Contains(o.Id))
            .Select((m, o) => new { m.UserId, o.Name }).ToListAsync();
        return users.Select(x => new SharedParticipant(x.Id.ToString(), x.UserName, x.DisplayName, memberships.Where(m => m.UserId == x.Id).Select(m => m.Name).Distinct().ToArray())).ToList();
    }
    /// <summary>
    /// 默认组织补齐前检查编码占用 包括已删除组织 不自动恢复用户删除的数据
    /// </summary>
    /// <param name="code">组织编码</param>
    /// <returns>是否已占用</returns>
    public Task<bool> OrganizationCodeReservedAsync(string code) => db.Queryable<Organization>().Where(x => x.Code == code).AnyAsync();

    /// <summary>
    /// 当前请求的主库身份目录连接
    /// </summary>
    private SqlSugarClient db => connections.Catalog;
    /// <summary>只更新本人小程序偏好。</summary>
    public Task<int> SaveMiniProgramPreferencesAsync(long id, string value) => db.Updateable<User>()
        .SetColumns(x => new User { MiniProgramPreferences = value, UpdatedAt = DateTime.UtcNow, UpdateByUserId = id })
        .Where(x => x.Id == id && !x.IsDeleted && x.Enabled).ExecuteCommandAsync();
    /// <summary>
    /// 手机号更换后撤销旧手机号证明 微信身份绑定本身保留
    /// </summary>
    /// <param name="id">账号标识</param>
    /// <returns>清理任务</returns>
    public Task<int> ClearPhoneBindingsAsync(long id) => db.Updateable<WechatBinding>()
        .SetColumns(x => new WechatBinding { VerifiedPhoneHash = "", PhoneVerifiedAt = null, UpdatedAt = DateTime.UtcNow, UpdateByUserId = id })
        .Where(x => x.UserId == id && !x.IsDeleted).ExecuteCommandAsync();
    /// <summary>
    /// 首次设置账号后同步组织成员的账号快照 不修改组织归属
    /// </summary>
    /// <param name="id">本人账号</param>
    /// <param name="name">新登录账号</param>
    /// <returns>同步任务</returns>
    public Task<int> RenameMembershipsAsync(long id, string name) => db.Updateable<OrganizationMember>()
        .SetColumns(x => new OrganizationMember { UserName = name, UpdatedAt = DateTime.UtcNow, UpdateByUserId = id }).Where(x => x.UserId == id && !x.IsDeleted).ExecuteCommandAsync();
    /// <summary>
    /// 只在验证手机号成功后标记本人手机号
    /// </summary>
    /// <param name="id">账号</param>
    /// <param name="phone">验证后的号码</param>
    /// <returns>写入行数</returns>
    public Task<int> MarkPhoneVerifiedAsync(long id, string phone) => db.Updateable<User>().SetColumns(x => new User { PhoneVerified = true })
        .Where(x => x.Id == id && x.Phone == phone && !x.IsDeleted).ExecuteCommandAsync();
    /// <summary>
    /// 单次查询验证账号 会话 组织和成员资格 不缓存跨请求认证状态
    /// </summary>
    /// <param name="userId">令牌账号</param>
    /// <param name="sessionId">令牌会话</param>
    /// <param name="organizationId">令牌登录组织</param>
    /// <param name="stamp">令牌安全标识</param>
    /// <param name="includeAccount">身份资料接口合并读取账号 其他请求只读取认证必要字段</param>
    /// <returns>有效组织上下文 无效时为空</returns>
    public async Task<ValidatedSession?> ValidateSessionAsync(long userId, long sessionId, long organizationId, string stamp, bool includeAccount = false)
    {
        var now = DateTime.UtcNow;
        if (organizationId == 0)
        {
            var accountQuery = db.Queryable<AuthSession>().InnerJoin<User>((s, u) => s.UserId == u.Id)
                .LeftJoin<SecurityPolicy>((s, u, p) => p.Code == "platform" && !p.IsDeleted)
                .Where((s, u, p) => s.Id == sessionId && s.UserId == userId && s.OrganizationId == null && !s.IsDeleted
                    && s.ExpiresAt > now && !u.IsDeleted && u.Enabled && u.SecurityStamp == stamp && (u.LockoutEnd == null || u.LockoutEnd <= now));
            // 普通请求只读取认证字段 避免反复传输头像 密码摘要等完整账号列
            return includeAccount
                ? await accountQuery.Select((s, u, p) => new ValidatedSession { IsAdministrator = u.IsAdministrator, Account = u, Policy = p }).FirstAsync()
                : await accountQuery.Select((s, u, p) => new ValidatedSession { IsAdministrator = u.IsAdministrator, Policy = p }).FirstAsync();
        }
        var query = db.Queryable<AuthSession>().InnerJoin<User>((s, u) => s.UserId == u.Id)
            .InnerJoin<Organization>((s, u, o) => s.OrganizationId == o.Id)
            .LeftJoin<SecurityPolicy>((s, u, o, p) => p.Code == "platform" && !p.IsDeleted)
            .Where((s, u, o, p) => s.Id == sessionId && s.UserId == userId && s.OrganizationId == organizationId
                && !s.IsDeleted && s.ExpiresAt > now && !u.IsDeleted && u.Enabled && u.SecurityStamp == stamp
                && !o.IsDeleted && o.Enabled && o.IsReady
                && (u.IsAdministrator || SqlFunc.Subqueryable<OrganizationMember>()
                    .Where(m => m.UserId == u.Id && m.OrganizationId == o.Id && !m.IsDeleted && m.Enabled).Any()));
        return includeAccount
            ? await query.Select((s, u, o, p) => new ValidatedSession { DatabaseName = o.DatabaseName, IsAdministrator = u.IsAdministrator, Policy = p, Account = u }).FirstAsync()
            : await query.Select((s, u, o, p) => new ValidatedSession { DatabaseName = o.DatabaseName, IsAdministrator = u.IsAdministrator, Policy = p }).FirstAsync();
    }
    /// <summary>
    /// 搜索组织内启用成员的有效账号 最多返回五十条
    /// </summary>
    public Task<List<User>> NotificationRecipientsAsync(long organizationId, string keyword) => db.Queryable<User>()
        .Where(x => !x.IsDeleted && x.Enabled && SqlFunc.Subqueryable<OrganizationMember>()
            .Where(m => !m.IsDeleted && m.Enabled && m.OrganizationId == organizationId && m.UserId == x.Id).Any())
        .WhereIF(!string.IsNullOrWhiteSpace(keyword), x => x.UserName.Contains(keyword) || x.DisplayName.Contains(keyword))
            .OrderBy(x => x.UserName).Take(50)
            .Select(x => new User { Id = x.Id, DisplayName = x.DisplayName, UserName = x.UserName }).ToListAsync();
    /// <summary>
    /// 精确查询有效组织成员 不以账号创建组织代替成员资格
    /// </summary>
    /// <param name="userId">账号</param>
    /// <param name="organizationId">目标组织</param>
    /// <returns>成员关系</returns>
    public Task<OrganizationMember?> MemberAsync(long userId, long organizationId)
        => db.Queryable<OrganizationMember>().Where(x => !x.IsDeleted && x.Enabled && x.UserId == userId && x.OrganizationId == organizationId).FirstAsync()!;
    /// <summary>
    /// 撤销指定组织成员的会话 不影响其他组织
    /// </summary>
    /// <param name="userId">账号</param>
    /// <param name="organizationId">组织</param>
    /// <returns>撤销任务</returns>
    public async Task RevokeOrganizationSessionsAsync(long userId, long organizationId)
        => await db.Updateable<AuthSession>().SetColumns(x => new AuthSession { IsDeleted = true, UpdatedAt = DateTime.UtcNow })
            .Where(x => !x.IsDeleted && x.UserId == userId && x.OrganizationId == organizationId).ExecuteCommandAsync();
    /// <summary>
    /// 精确查询全局唯一登录名 仅供密码验证
    /// </summary>
    /// <param name="name">规范登录名</param>
    /// <returns>账号</returns>
    public async Task<User?> FindUserAsync(string name) => BaseRepository<User>.NormalizeUtc(await db.Queryable<User>().Where(x => !x.IsDeleted && x.NormalizedUserName == name).FirstAsync());
    /// <summary>
    /// 精确读取认证账号 不作为管理列表查询入口
    /// </summary>
    /// <param name="id">账号标识</param>
    /// <returns>账号</returns>
    public async Task<User?> AccountAsync(long id) => BaseRepository<User>.NormalizeUtc(await db.Queryable<User>().Where(x => !x.IsDeleted && x.Id == id).FirstAsync());
    /// <summary>
    /// 本人资料只更新可编辑列 保留账号安全状态
    /// </summary>
    /// <param name="id">当前认证账号</param>
    /// <param name="input">已校验资料</param>
    /// <returns>受影响行数</returns>
    public Task<int> SaveProfileAsync(long id, PersonalProfileDto input) => db.Updateable<User>()
        .SetColumns(x => new User { DisplayName = input.DisplayName, Phone = input.Phone, Email = input.Email, Gender = input.Gender,
            AvatarData = input.AvatarData, UpdatedAt = DateTime.UtcNow, UpdateByUserId = id })
        .Where(x => x.Id == id && !x.IsDeleted && x.Enabled).ExecuteCommandAsync();
    /// <summary>
    /// 检查初始化账号是否曾创建
    /// </summary>
    /// <param name="name">规范登录名</param>
    /// <returns>是否占用</returns>
    public Task<bool> UserNameReservedAsync(string name) => db.Queryable<User>().Where(x => x.NormalizedUserName == name).AnyAsync();
    /// <summary>
    /// Identity 保存密码摘要 锁定状态与安全标识 调用方负责验证身份
    /// </summary>
    /// <param name="user">账号</param>
    /// <param name="creating">是否创建</param>
    /// <returns>保存任务</returns>
    public async Task SaveAccountAsync(User user, bool creating)
    {
        if (creating) { await db.Insertable(user).ExecuteCommandAsync(); }
        else
        {
            user.UpdatedAt = DateTime.UtcNow;
            user.UpdateByUserId = CurrentUser.ActorId(http.HttpContext);
            await db.Updateable(user).Where(x => x.Id == user.Id && !x.IsDeleted).ExecuteCommandAsync();
        }
    }
    /// <summary>
    /// Identity 账号软删除
    /// </summary>
    /// <param name="user">已授权账号</param>
    /// <returns>删除任务</returns>
    public async Task DeleteAccountAsync(User user) => await db.Updateable<User>().SetColumns(x => x.IsDeleted == true).Where(x => x.Id == user.Id).ExecuteCommandAsync();
    /// <summary>
    /// 从可信组织目录读取组织数据库
    /// </summary>
    /// <param name="id">组织标识</param>
    /// <returns>组织记录</returns>
    public Task<Organization?> OrganizationAsync(long id) => db.Queryable<Organization>().Where(x => x.Id == id && !x.IsDeleted && x.IsReady).FirstAsync()!;
    /// <summary>
    /// 校验账号在选定组织的登录资格 管理员可选择所有启用组织
    /// </summary>
    /// <param name="user">经过认证的账号</param>
    /// <param name="id">组织</param>
    /// <returns>是否允许</returns>
    public Task<bool> CanLoginAsync(User user, long id) => LoginOrganizationQuery(user, id).AnyAsync();

    // 平台管理员身份来自主库账号表 管理员不查询组织成员关系
    /// <summary>
    /// 构造组织状态与当前账号登录资格查询
    /// </summary>
    /// <param name="user">已验证的主库账号</param>
    /// <param name="id">所选组织标识</param>
    /// <returns>按管理员身份区分的组织查询</returns>
    private ISugarQueryable<Organization> LoginOrganizationQuery(User user, long id) => db.Queryable<Organization>()
        .Where(x => !x.IsDeleted && x.Enabled && x.IsReady && x.Id == id)
        .WhereIF(!user.IsAdministrator, x => SqlFunc.Subqueryable<OrganizationMember>()
            .Where(m => !m.IsDeleted && m.Enabled && m.UserId == user.Id && m.OrganizationId == id).Any());

    /// <summary>
    /// 在主库一次查询组织状态与当前账号的登录资格
    /// </summary>
    /// <param name="user">已经验证密码的主库账号</param>
    /// <param name="id">所选组织标识</param>
    /// <returns>允许登录的组织或空值</returns>
    public Task<Organization?> LoginOrganizationAsync(User user, long id) => LoginOrganizationQuery(user, id).FirstAsync()!;
    /// <summary>
    /// 登录页预加载启用组织 只返回公开字段
    /// </summary>
    /// <param name="defaultCode">默认组织编码</param>
    /// <returns>可选组织</returns>
    /// <param name="user">用户标识。</param>
    public async Task<List<LoginOrganizationOption>> LoginOrganizationsAsync(string defaultCode, User user)
    {
        var rows = await db.Queryable<Organization>().Where(x => !x.IsDeleted && x.Enabled && x.IsReady)
            .WhereIF(!user.IsAdministrator, x => SqlFunc.Subqueryable<OrganizationMember>().Where(m => m.UserId == user.Id && m.OrganizationId == x.Id && !m.IsDeleted && m.Enabled).Any())
            .OrderBy(x => x.Name).Select(x => new { x.Id, x.Name, x.Code }).ToListAsync();
        return rows.OrderByDescending(x => x.Code == defaultCode)
            .Select(x => new LoginOrganizationOption(x.Id, x.Name, x.Code)).ToList();
    }
    /// <summary>
    /// 精确查询会话 仅供令牌验证
    /// </summary>
    /// <param name="id">会话标识</param>
    /// <returns>会话</returns>
    public async Task<AuthSession?> SessionAsync(long id) => BaseRepository<AuthSession>.NormalizeUtc(await db.Queryable<AuthSession>().Where(x => !x.IsDeleted && x.Id == id).FirstAsync());
    /// <summary>
    /// 精确读取随机刷新令牌摘要
    /// </summary>
    /// <param name="hash">摘要</param>
    /// <returns>刷新记录</returns>
    public async Task<RefreshToken?> FindRefreshAsync(string hash) => BaseRepository<RefreshToken>.NormalizeUtc(await db.Queryable<RefreshToken>().Where(x => !x.IsDeleted && x.TokenHash == hash).FirstAsync());
    /// <summary>
    /// 查询账号仍有效的会话 可限制通知所属组织
    /// </summary>
    /// <param name="userId">账号</param>
    /// <param name="organizationId">通知组织或空值</param>
    /// <param name="clientType">客户端类型 空值为全部端</param>
    /// <returns>有效会话标识</returns>
    public Task<List<long>> ActiveSessionIdsAsync(long userId, long? organizationId = null, string? clientType = null) => db.Queryable<AuthSession>()
        .Where(x => x.UserId == userId && !x.IsDeleted && x.ExpiresAt > DateTime.UtcNow)
        .WhereIF(organizationId.HasValue, x => x.OrganizationId == organizationId)
        .WhereIF(clientType != null, x => x.ClientType == clientType).Select(x => x.Id).ToListAsync();
    /// <summary>
    /// 撤销账号指定端会话 空值保持安全操作的全端撤销
    /// </summary>
    /// <param name="userId">账号</param>
    /// <param name="clientType">指定客户端 空值撤销全部端</param>
    /// <returns>撤销任务</returns>
    public async Task RevokeSessionsAsync(long userId, string? clientType = null)
    {
        await db.Updateable<AuthSession>().SetColumns(x => new AuthSession { IsDeleted = true, UpdatedAt = DateTime.UtcNow })
            .Where(x => x.UserId == userId && !x.IsDeleted).WhereIF(clientType != null, x => x.ClientType == clientType).ExecuteCommandAsync();
        await db.Updateable<RefreshToken>().SetColumns(x => new RefreshToken { IsDeleted = true, UpdatedAt = DateTime.UtcNow })
            .Where(x => !x.IsDeleted && SqlFunc.Subqueryable<AuthSession>().Where(s => s.Id == x.SessionId && s.UserId == userId && (clientType == null || s.ClientType == clientType)).Any()).ExecuteCommandAsync();
    }
    /// <summary>
    /// 精确撤销凭据所属会话及全部刷新令牌 不依赖列表数据权限
    /// </summary>
    /// <param name="sessionId">会话标识</param>
    /// <param name="userId">凭据所属账号</param>
    /// <param name="actor">操作账号</param>
    /// <returns>撤销任务</returns>
    public async Task RevokeSessionAsync(long sessionId, long userId, long actor)
    {
        await db.Updateable<AuthSession>().SetColumns(x => new AuthSession { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
            .Where(x => x.Id == sessionId && x.UserId == userId && !x.IsDeleted).ExecuteCommandAsync();
        await db.Updateable<RefreshToken>().SetColumns(x => new RefreshToken { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = actor })
            .Where(x => x.SessionId == sessionId && !x.IsDeleted
                && SqlFunc.Subqueryable<AuthSession>().Where(s => s.Id == x.SessionId && s.UserId == userId).Any()).ExecuteCommandAsync();
    }

    /// <summary>
    /// 在认证失败时记录最小登录日志 不能查询任何组织数据
    /// </summary>
    /// <param name="log">登录结果</param>
    /// <returns>写入任务</returns>
    public async Task WriteLoginAsync(LoginLog log) => await db.Insertable(log).ExecuteCommandAsync();

    /// <summary>身份与会话：保存认证会话。</summary>
    /// <param name="session">认证会话标识。</param>
    /// <returns>操作结果。</returns>
    public Task<int> InsertSessionAsync(AuthSession session) => db.Insertable(session).ExecuteCommandAsync();
    /// <summary>身份与会话：退出指定组织并刷新会话。</summary>
    /// <param name="user">用户标识。</param>
    /// <param name="organization">组织标识。</param>
    /// <returns>操作结果。</returns>
    public Task<int> LeaveOrganizationAsync(long user, long organization) => db.Updateable<OrganizationMember>()
        .SetColumns(x => new OrganizationMember { IsDeleted = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = user })
        .Where(x => x.UserId == user && x.OrganizationId == organization && !x.IsDeleted).ExecuteCommandAsync();
    /// <summary>跨组织定向邀请只接受精确账号搜索 不暴露平台账号目录</summary>
    public Task<List<User>> SharedParticipantsAsync(string name)
    {
        var normalized = (name ?? "").Trim().ToUpperInvariant();
        return db.Queryable<User>().Where(x => !x.IsDeleted && x.Enabled && normalized != "" && x.NormalizedUserName == normalized)
            .Select(x => new User { Id = x.Id, UserName = x.UserName, DisplayName = x.DisplayName }).Take(1).ToListAsync();
    }
    /// <summary>身份与会话：保存刷新令牌。</summary>
    /// <param name="token">取消令牌。</param>
    /// <returns>操作结果。</returns>
    public Task<int> InsertRefreshAsync(RefreshToken token) => db.Insertable(token).ExecuteCommandAsync();
    /// <summary>身份与会话：消费刷新令牌并标记使用时间。</summary>
    /// <param name="id">标识。</param>
    /// <param name="consumedAt">令牌消费时间。</param>
    /// <returns>操作结果。</returns>
    public Task<int> ConsumeRefreshAsync(long id, DateTime consumedAt) => db.Updateable<RefreshToken>()
        .SetColumns(x => x.ConsumedAt == consumedAt).Where(x => x.Id == id && !x.IsDeleted && x.ConsumedAt == null).ExecuteCommandAsync();
}

/// <summary>
/// 认证成功所需的最小组织上下文
/// </summary>
public sealed class ValidatedSession
{
    /// <summary>
    /// 本次认证已验证账号 仅在当前请求复用
    /// </summary>
    public User? Account { get; set; }
    /// <summary>
    /// 与认证同一快照读取的平台安全规则
    /// </summary>
    public SecurityPolicy? Policy { get; set; }
    /// <summary>
    /// 经过主库验证的组织数据库名称
    /// </summary>
    public string DatabaseName { get; set; } = "";
    /// <summary>
    /// 账号当前的平台管理员标记
    /// </summary>
    public bool IsAdministrator { get; set; }
}
