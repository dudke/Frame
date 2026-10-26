// 页面路由 /organization/departments
using API.Common.Dtos;
namespace API.Domains.OrganizationManagement.Dtos;

/// <summary>
/// 部门管理公开字段
/// </summary>
public sealed class DepartmentDto : BaseDto
{
    /// <summary>
    /// 部门名称
    /// </summary>
    public string Name { get; set; } = "";
    /// <summary>
    /// 部门编码
    /// </summary>
    public string Code { get; set; } = "";
    /// <summary>
    /// 上级部门
    /// </summary>
    public long? ParentId { get; set; }
    /// <summary>
    /// 排序
    /// </summary>
    public int Sort { get; set; }
    /// <summary>
    /// 启用状态
    /// </summary>
    public bool Enabled { get; set; } = true;
}
