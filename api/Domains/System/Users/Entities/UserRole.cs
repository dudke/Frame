// 页面路由 /system/users
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.SystemManagement.Entities;

/// <summary>
/// 用户角色关联
/// </summary>
[SugarTable("auth_user_role", TableDescription = "用户角色关联")]
[SugarIndex("ix_auth_user_role_owner", nameof(UserId), OrderByType.Asc)]
public sealed class UserRole : BaseEntity
{
    /// <summary>
    /// 用户标识
    /// </summary>
    [SugarColumn(ColumnDescription = "用户标识")]
    public long UserId { get; set; }
    /// <summary>
    /// 角色标识
    /// </summary>
    [SugarColumn(ColumnDescription = "角色标识")]
    public long RoleId { get; set; }
}
