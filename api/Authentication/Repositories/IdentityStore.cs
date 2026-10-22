// 页面路由 /login
using API.Domains.SystemManagement.Entities;
// 登录认证与身份 持久化边界
using Microsoft.AspNetCore.Identity;

namespace API.Authentication.Repositories;
/// <summary>
/// ASP NET Core Identity 的 SqlSugar 用户存储 密码算法和校验由 Identity 提供
/// </summary>
/// <param name="identity">账号查询仓储</param>
public sealed class IdentityStore(IdentityRepository identity) :
    IUserPasswordStore<User>, IUserSecurityStampStore<User>, IUserLockoutStore<User>
{
    #region Identity 存储适配
    /// <summary>
    /// 释放存储资源 请求数据库客户端由依赖注入作用域管理
    /// </summary>
    public void Dispose() { }
    /// <summary>
    /// 读取用户标识
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<string> GetUserIdAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.Id.ToString());
    /// <summary>
    /// 读取登录账号
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<string?> GetUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.UserName);
    /// <summary>
    /// 设置登录账号
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="userName">登录账号</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task SetUserNameAsync(User user, string? userName, CancellationToken cancellationToken) { user.UserName = userName ?? ""; return Task.CompletedTask; }
    /// <summary>
    /// 读取规范账号
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.NormalizedUserName);
    /// <summary>
    /// 设置规范账号
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="normalizedName">规范账号</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken cancellationToken) { user.NormalizedUserName = normalizedName ?? ""; return Task.CompletedTask; }
    /// <summary>
    /// 创建用户或实体
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public async Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken) { await identity.SaveAccountAsync(user, true); return IdentityResult.Success; }
    /// <summary>
    /// 保存实体变更
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public async Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken) { await identity.SaveAccountAsync(user, false); return IdentityResult.Success; }
    /// <summary>
    /// 软删除用户
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public async Task<IdentityResult> DeleteAsync(User user, CancellationToken cancellationToken) { await identity.DeleteAccountAsync(user); return IdentityResult.Success; }
    /// <summary>
    /// 按主键读取用户
    /// </summary>
    /// <param name="userId">用户主键文本</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<User?> FindByIdAsync(string userId, CancellationToken cancellationToken) => long.TryParse(userId, out var id) ? identity.AccountAsync(id) : Task.FromResult<User?>(null);
    /// <summary>
    /// 按规范账号读取用户
    /// </summary>
    /// <param name="normalizedUserName">规范账号</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) => identity.FindUserAsync(normalizedUserName);
    /// <summary>
    /// 设置 Identity 生成的密码摘要
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="passwordHash">密码摘要</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task SetPasswordHashAsync(User user, string? passwordHash, CancellationToken cancellationToken) { user.PasswordHash = passwordHash ?? ""; return Task.CompletedTask; }
    /// <summary>
    /// 读取密码摘要
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<string?> GetPasswordHashAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.PasswordHash);
    /// <summary>
    /// 检查用户是否设置密码
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<bool> HasPasswordAsync(User user, CancellationToken cancellationToken) => Task.FromResult(!string.IsNullOrEmpty(user.PasswordHash));
    /// <summary>
    /// 设置用户安全标识
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="stamp">安全标识</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task SetSecurityStampAsync(User user, string stamp, CancellationToken cancellationToken) { user.SecurityStamp = stamp; return Task.CompletedTask; }
    /// <summary>
    /// 读取用户安全标识
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<string?> GetSecurityStampAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.SecurityStamp);
    /// <summary>
    /// 读取登录锁定截止时间
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<DateTimeOffset?> GetLockoutEndDateAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.LockoutEnd.HasValue ? (DateTimeOffset?)new DateTimeOffset(user.LockoutEnd.Value) : null);
    /// <summary>
    /// 设置登录锁定截止时间
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="lockoutEnd">锁定截止时间</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task SetLockoutEndDateAsync(User user, DateTimeOffset? lockoutEnd, CancellationToken cancellationToken) { user.LockoutEnd = lockoutEnd?.UtcDateTime; return Task.CompletedTask; }
    /// <summary>
    /// 增加连续登录失败次数
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<int> IncrementAccessFailedCountAsync(User user, CancellationToken cancellationToken) => Task.FromResult(++user.AccessFailedCount);
    /// <summary>
    /// 清零连续登录失败次数
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task ResetAccessFailedCountAsync(User user, CancellationToken cancellationToken) { user.AccessFailedCount = 0; return Task.CompletedTask; }
    /// <summary>
    /// 读取连续登录失败次数
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<int> GetAccessFailedCountAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.AccessFailedCount);
    /// <summary>
    /// 所有账号统一启用登录锁定保护
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task<bool> GetLockoutEnabledAsync(User user, CancellationToken cancellationToken) => Task.FromResult(true);
    /// <summary>
    /// 锁定策略固定启用 不允许单独关闭
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="enabled">启用标记 统一策略不允许关闭</param>
    /// <param name="cancellationToken">取消标识</param>
    /// <returns>操作结果或完成任务</returns>
    public Task SetLockoutEnabledAsync(User user, bool enabled, CancellationToken cancellationToken) => Task.CompletedTask;
    #endregion
}
