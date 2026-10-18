using API.Common.Entities;
using SqlSugar;

namespace API.Domains.OrganizationManagement.Entities;

/// <summary>
/// 共享账号的组织成员关系 部门与岗位独立归属各组织
/// </summary>
[SugarTable("auth_organization_member", TableDescription = "组织成员")]
[SugarIndex("ux_organization_member", nameof(OrganizationId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, true)]
public sealed class OrganizationMember : BaseEntity
{
    /// <summary>
    /// 共享账号
    /// </summary>
    [SugarColumn(ColumnDescription = "共享账号")]
    public long UserId { get; set; }
    /// <summary>
    /// 不可更改的登录账号 用于查询和导入匹配
    /// </summary>
    [SugarColumn(ColumnDescription = "登录账号", Length = 100)]
    public string UserName { get; set; } = "";
    /// <summary>
    /// 当前组织部门
    /// </summary>
    [SugarColumn(ColumnDescription = "所属部门", IsNullable = true)]
    public long? DepartmentId { get; set; }
    /// <summary>
    /// 当前组织岗位
    /// </summary>
    [SugarColumn(ColumnDescription = "所属岗位", IsNullable = true)]
    public long? PositionId { get; set; }
    /// <summary>
    /// 是否具有该组织管理资格 动作仍校验目标组织角色权限
    /// </summary>
    [SugarColumn(ColumnDescription = "组织管理员")]
    public bool IsOrganizationAdministrator { get; set; }
    /// <summary>
    /// 成员状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")]
    public bool Enabled { get; set; } = true;
}
