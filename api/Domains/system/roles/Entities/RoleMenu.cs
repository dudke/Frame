// 页面路由 /system/roles
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.SystemManagement.Entities;

/// <summary>
/// 角色菜单关联
/// </summary>
[SugarTable("auth_role_menu", TableDescription = "角色菜单关联")]
[SugarIndex("ix_auth_role_menu_owner", nameof(RoleId), OrderByType.Asc)]
public sealed class RoleMenu : BaseEntity
{
    /// <summary>
    /// 角色标识
    /// </summary>
    [SugarColumn(ColumnDescription = "角色标识")]
    public long RoleId { get; set; }
    /// <summary>
    /// 菜单标识
    /// </summary>
    [SugarColumn(ColumnDescription = "菜单标识")]
    public long MenuId { get; set; }
}
