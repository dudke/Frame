// 页面路由 /system/menus
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.SystemManagement.Entities;

/// <summary>
/// 系统菜单
/// </summary>
[SugarTable("sys_menu", TableDescription = "系统菜单")]
[SugarIndex("ux_sys_menu_code", nameof(OrganizationId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Menu : BaseEntity
{
    /// <summary>
    /// 菜单名称
    /// </summary>
    [SugarColumn(ColumnDescription = "菜单名称", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>
    /// 菜单编码
    /// </summary>
    [SugarColumn(ColumnDescription = "菜单编码", Length = 100)]
    public string Code { get; set; } = "";
    /// <summary>
    /// 上级菜单标识
    /// </summary>
    [SugarColumn(ColumnDescription = "上级菜单标识", IsNullable = true)]
    public long? ParentId { get; set; }
    /// <summary>
    /// 前端路径
    /// </summary>
    [SugarColumn(ColumnDescription = "前端路径", Length = 300)]
    public string Path { get; set; } = "";
    /// <summary>
    /// 前端组件
    /// </summary>
    [SugarColumn(ColumnDescription = "前端组件", Length = 300)]
    public string Component { get; set; } = "";
    /// <summary>
    /// 关联权限编码
    /// </summary>
    [SugarColumn(ColumnDescription = "关联权限编码", Length = 100)]
    public string PermissionCode { get; set; } = "";
    /// <summary>
    /// 菜单类型 目录 菜单 按钮
    /// </summary>
    [SugarColumn(ColumnDescription = "菜单类型 目录 菜单 按钮", Length = 20)]
    public string Kind { get; set; } = "menu";
    /// <summary>
    /// 排序
    /// </summary>
    [SugarColumn(ColumnDescription = "排序")]
    public int Sort { get; set; }
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")]
    public bool Enabled { get; set; } = true;
}
