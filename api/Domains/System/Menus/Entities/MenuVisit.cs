// 页面路由 /system/menus
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.SystemManagement.Entities;

/// <summary>
/// 本人在组织内的菜单访问累计次数和最近访问时间
/// </summary>
[SugarTable("sys_menu_visit", TableDescription = "菜单访问统计")]
[SugarIndex("ux_sys_menu_visit_owner", nameof(OrganizationId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, nameof(MenuId), OrderByType.Asc, true)]
[SugarIndex("ix_sys_menu_visit_recent", nameof(OrganizationId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, nameof(LastVisitedAt), OrderByType.Desc)]
public sealed class MenuVisit : BaseEntity
{
    /// <summary>
    /// 访问账号 由后端身份确定
    /// </summary>
    [SugarColumn(ColumnDescription = "访问账号")]
    public long UserId { get; set; }
    /// <summary>
    /// 当前组织菜单
    /// </summary>
    [SugarColumn(ColumnDescription = "菜单")]
    public long MenuId { get; set; }
    /// <summary>
    /// 成功进入菜单页面的累计次数
    /// </summary>
    [SugarColumn(ColumnDescription = "访问次数")]
    public long VisitCount { get; set; }
    /// <summary>
    /// 最后进入页面的服务器时间
    /// </summary>
    [SugarColumn(ColumnDescription = "最后访问时间", ColumnDataType = "timestamp with time zone")]
    public DateTime LastVisitedAt { get; set; } = DateTime.UtcNow;
}
