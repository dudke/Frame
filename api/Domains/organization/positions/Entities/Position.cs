// 页面路由 /organization/positions
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.OrganizationManagement.Entities;

/// <summary>
/// 组织岗位
/// </summary>
[SugarTable("org_position", TableDescription = "组织岗位")]
[SugarIndex("ux_org_position_code", nameof(OrganizationId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Position : BaseEntity
{
    /// <summary>
    /// 岗位名称
    /// </summary>
    [SugarColumn(ColumnDescription = "岗位名称", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>
    /// 岗位编码
    /// </summary>
    [SugarColumn(ColumnDescription = "岗位编码", Length = 100)]
    public string Code { get; set; } = "";
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")]
    public bool Enabled { get; set; } = true;
}
