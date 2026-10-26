using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Personal.Entities;

/// <summary>平台个人角色，不继承任何组织角色。</summary>
[SugarTable("personal_role")]
public sealed class PersonalRole : BaseEntity
{
    [SugarColumn(Length = 100)] public string Code { get; set; } = "";
    public bool Enabled { get; set; } = true;
}
[SugarTable("personal_user_role")]
public sealed class PersonalUserRole : BaseEntity
{
    public long UserId { get; set; }
    public long RoleId { get; set; }
}
/// <summary>使用菜单按钮编码授予功能权限，空权限编码仅用于目录。</summary>
[SugarTable("personal_role_menu")]
public sealed class PersonalRoleMenu : BaseEntity
{
    public long RoleId { get; set; }
    [SugarColumn(Length = 100)] public string MenuCode { get; set; } = "";
}
/// <summary>平台明确授予的账号读取范围，与功能按钮权限同时校验。</summary>
[SugarTable("personal_read_grant")]
public sealed class PersonalReadGrant : BaseEntity
{
    public long ReaderUserId { get; set; }
    public long OwnerUserId { get; set; }
    [SugarColumn(Length = 32)] public string Resource { get; set; } = "";
    public bool Enabled { get; set; } = true;
}
