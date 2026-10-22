// 页面路由 /organization/departments
// 页面路由 /organization/positions
// 页面路由 /system/users
using API.Domains.Platform.Entities;
using System.ComponentModel;
using SqlSugar;

namespace API.Domains.OrganizationManagement.Entities;

/// <summary>
/// 角色数据范围 全部始终限制在本次登录组织内
/// </summary>
public enum DataScope
{
    /// <summary>
    /// 本组织全部
    /// </summary>
    [Description("本组织全部")]
    Organization = 0,
    /// <summary>
    /// 本部门
    /// </summary>
    [Description("本部门")]
    Department = 1,
    /// <summary>
    /// 本部门及下级
    /// </summary>
    [Description("本部门及下级")]
    DepartmentTree = 2,
    /// <summary>
    /// 仅本人
    /// </summary>
    [Description("仅本人")]
    Self = 3
}
