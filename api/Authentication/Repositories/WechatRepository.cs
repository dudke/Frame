using API.Authentication.Entities;
using API.Infrastructure;

namespace API.Authentication.Repositories;

/// <summary>
/// 微信绑定的主库持久化边界
/// </summary>
/// <param name="connections">主库连接</param>
public sealed class WechatRepository(DatabaseConnections connections)
{
    /// <summary>
    /// 只按已经确认过的手机号摘要查账号 重复匹配时拒绝自动登录
    /// </summary>
    /// <param name="hash">服务端验证后的手机号摘要</param>
    /// <returns>最多两个不同账号标识</returns>
    public Task<List<long>> VerifiedUserIdsAsync(string hash) => connections.Catalog.Queryable<WechatBinding>()
        .Where(x => !x.IsDeleted && x.VerifiedPhoneHash == hash && x.PhoneVerifiedAt != null).Select(x => x.UserId).Distinct().Take(2).ToListAsync();
    /// <summary>
    /// 授权绑定时保存本人的微信验证手机号 保留账号和权限字段
    /// </summary>
    /// <param name="userId">已验证的本人账号</param>
    /// <param name="phone">微信服务端返回的手机号</param>
    /// <returns>更新行数</returns>
    public Task<int> SavePhoneAsync(long userId, string phone) => connections.Catalog.Updateable<API.Domains.SystemManagement.Entities.User>()
        .SetColumns(x => new API.Domains.SystemManagement.Entities.User { Phone = phone, PhoneVerified = true, UpdatedAt = DateTime.UtcNow, UpdateByUserId = userId })
        .Where(x => x.Id == userId && !x.IsDeleted && x.Enabled).ExecuteCommandAsync();
    /// <summary>
    /// 查找身份的绑定记录 包含已解绑记录以复用唯一键
    /// </summary>
    /// <param name="hash">服务端生成的身份摘要</param>
    /// <returns>绑定记录</returns>
    public Task<WechatBinding> FindAsync(string hash) => connections.Catalog.Queryable<WechatBinding>().Where(item => item.IdentityHash == hash).FirstAsync();
    /// <summary>
    /// 插入新的绑定
    /// </summary>
    /// <param name="binding">绑定与审计</param>
    /// <returns>写入行数</returns>
    public Task<int> InsertAsync(WechatBinding binding) => connections.Catalog.Insertable(binding).ExecuteCommandAsync();
    /// <summary>
    /// 更新绑定或软删除状态
    /// </summary>
    /// <param name="binding">完整绑定</param>
    /// <returns>写入行数</returns>
    public Task<int> UpdateAsync(WechatBinding binding) => connections.Catalog.Updateable(binding).ExecuteCommandAsync();
    /// <summary>
    /// 恢复同一微信注册过程的普通账号 不按可编辑联系号码认领其他账号
    /// </summary>
    /// <param name="name">服务器生成的微信账号</param>
    /// <param name="phone">微信已验证手机号</param>
    /// <returns>对应注册账号</returns>
    public Task<API.Domains.SystemManagement.Entities.User> RegisteredUserAsync(string name, string phone)
        => connections.Catalog.Queryable<API.Domains.SystemManagement.Entities.User>()
            .Where(x => x.UserName == name && x.Phone == phone && x.PhoneVerified && !x.IsDeleted && x.Enabled).FirstAsync();

    /// <summary>
    /// 查询本人有效绑定
    /// </summary>
    /// <param name="userId">认证账号</param>
    /// <returns>绑定存在状态</returns>
    public Task<bool> ExistsAsync(long userId) => connections.Catalog.Queryable<WechatBinding>().Where(item => item.UserId == userId && !item.IsDeleted).AnyAsync();
}
