// 页面路由 /system/roles
using API.Common.Entities;
using API.Domains.OrganizationManagement.Entities;
using SqlSugar;

namespace API.Domains.SystemManagement.Entities;

/// <summary>
/// 系统角色
/// </summary>
[SugarTable("auth_role", TableDescription = "系统角色")]
[SugarIndex("ux_auth_role_code", nameof(OrganizationId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Role : BaseEntity
{
    /// <summary>
    /// 数据范围 同一资源的多个角色取允许范围的并集
    /// </summary>
    [SugarColumn(ColumnDescription = "数据范围", ColumnDataType = "integer")]
    public DataScope DataScope { get; set; } = DataScope.Self;
    /// <summary>
    /// 角色名称
    /// </summary>
    [SugarColumn(ColumnDescription = "角色名称", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>
    /// 角色编码
    /// </summary>
    [SugarColumn(ColumnDescription = "角色编码", Length = 100)]
    public string Code { get; set; } = "";
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")]
    public bool Enabled { get; set; } = true;
}
