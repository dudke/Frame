// 登录认证与身份 持久化边界
using API.Infrastructure;
using API.Entities;
using API.Services;
using SqlSugar;
namespace API.Repositories;
/// <summary>
/// 身份认证专用仓储 匿名认证只开放精确账号和令牌查找 授权关系遵守组织边界
/// </summary>
/// <param name="connections">主库与组织库连接</param>
/// <param name="http">审计上下文</param>
public sealed class IdentityRepository(DatabaseConnections connections, IHttpContextAccessor http)
{
    /// <summary>
    /// 默认组织补齐前检查编码占用 包括已删除组织 不自动恢复用户删除的数据
    /// </summary>
    /// <param name="code">组织编码</param>
    /// <returns>是否已占用</returns>
    public Task<bool> OrganizationCodeReservedAsync(string code) => db.Queryable<Organization>().Where(x => x.Code == code).AnyAsync();

    private SqlSugarClient db => connections.Catalog;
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
        if (creating) await db.Insertable(user).ExecuteCommandAsync();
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
    public Task<bool> CanLoginAsync(User user, long id) => db.Queryable<Organization>().Where(x => !x.IsDeleted && x.Enabled && x.IsReady && x.Id == id && (user.IsAdministrator || SqlFunc.Subqueryable<OrganizationMember>().Where(m => !m.IsDeleted && m.Enabled && m.UserId == user.Id && m.OrganizationId == id).Any())).AnyAsync();
    /// <summary>
    /// 验证密码后读取可选组织
    /// </summary>
    /// <param name="user">经过认证的账号</param>
    /// <returns>可选组织</returns>
    public Task<List<Organization>> LoginOrganizationsAsync(User user) => db.Queryable<Organization>().Where(x => !x.IsDeleted && x.Enabled && x.IsReady && (user.IsAdministrator || SqlFunc.Subqueryable<OrganizationMember>().Where(m => !m.IsDeleted && m.Enabled && m.UserId == user.Id && m.OrganizationId == x.Id).Any())).OrderBy(x => x.CreatedAt).ToListAsync();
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
    /// 撤销账号全部会话
    /// </summary>
    /// <param name="userId">账号</param>
    /// <returns>撤销任务</returns>
    public async Task RevokeSessionsAsync(long userId) => await db.Updateable<AuthSession>().SetColumns(x => new AuthSession { IsDeleted = true, UpdatedAt = DateTime.UtcNow }).Where(x => x.UserId == userId && !x.IsDeleted).ExecuteCommandAsync();
    /// <summary>
    /// 在认证失败时记录最小登录日志 不能查询任何组织数据
    /// </summary>
    /// <param name="log">登录结果</param>
    /// <returns>写入任务</returns>
    public async Task WriteLoginAsync(LoginLog log) => await db.Insertable(log).ExecuteCommandAsync();
}
