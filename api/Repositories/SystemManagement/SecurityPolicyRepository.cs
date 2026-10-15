using API.Entities;
using API.Infrastructure;
namespace API.Repositories;
/// <summary>
/// 平台账号策略仓储 仅访问共享主库
/// </summary>
/// <param name="connections">请求内数据库连接</param>
public sealed class SecurityPolicyRepository(DatabaseConnections connections)
{
    /// <summary>
    /// 读取平台账号策略
    /// </summary>
    /// <returns>策略或空值</returns>
    public Task<SecurityPolicy?> GetAsync() => connections.Catalog.Queryable<SecurityPolicy>()
        .Where(x => x.Code == "platform" && !x.IsDeleted).FirstAsync()!;
    /// <summary>
    /// 原子保存平台策略并维护审计字段
    /// </summary>
    /// <param name="row">服务端构造的策略</param>
    /// <returns>写入任务</returns>
    public Task SaveAsync(SecurityPolicy row) => connections.Catalog.Ado.ExecuteCommandAsync("""
        INSERT INTO sys_security_policy (id,created_at,created_by_user_id,is_deleted,code,password_min_length,password_max_length,
          lockout_attempts,lockout_minutes,require_digit,require_uppercase,require_lowercase,require_non_alphanumeric)
        VALUES (@Id,@CreatedAt,@CreatedByUserId,false,'platform',@PasswordMinLength,@PasswordMaxLength,@LockoutAttempts,@LockoutMinutes,
          @RequireDigit,@RequireUppercase,@RequireLowercase,@RequireNonAlphanumeric)
        ON CONFLICT (code) DO UPDATE SET password_min_length=EXCLUDED.password_min_length,password_max_length=EXCLUDED.password_max_length,
          lockout_attempts=EXCLUDED.lockout_attempts,lockout_minutes=EXCLUDED.lockout_minutes,require_digit=EXCLUDED.require_digit,
          require_uppercase=EXCLUDED.require_uppercase,require_lowercase=EXCLUDED.require_lowercase,
          require_non_alphanumeric=EXCLUDED.require_non_alphanumeric,is_deleted=false,
          updated_at=EXCLUDED.created_at,update_by_user_id=EXCLUDED.created_by_user_id
        """, new { row.Id, row.CreatedAt, row.CreatedByUserId, row.PasswordMinLength, row.PasswordMaxLength,
            row.LockoutAttempts, row.LockoutMinutes, row.RequireDigit, row.RequireUppercase, row.RequireLowercase, row.RequireNonAlphanumeric });
}
