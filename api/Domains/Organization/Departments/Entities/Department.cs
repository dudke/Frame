// 页面路由 /organization/departments
using API.Common.Entities;
using System.ComponentModel;
using SqlSugar;

namespace API.Domains.OrganizationManagement.Entities;

/// <summary>
/// 组织内部部门树 保存于当前组织业务库
/// </summary>
[SugarTable("sys_department", TableDescription = "组织部门")]
[SugarIndex("ux_sys_department_code", nameof(OrganizationId), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class Department : BaseEntity
{
    /// <summary>
    /// 部门名称
    /// </summary>
    [SugarColumn(ColumnDescription = "部门名称", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>
    /// 部门编码 包含已删除记录的组织内唯一编码
    /// </summary>
    [SugarColumn(ColumnDescription = "部门编码", Length = 100)]
    public string Code { get; set; } = "";
    /// <summary>
    /// 上级部门
    /// </summary>
    [SugarColumn(ColumnDescription = "上级部门", IsNullable = true)]
    public long? ParentId { get; set; }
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
