// 页面路由 /system/roles
using API.Common.Dtos;
using API.Domains.OrganizationManagement.Entities;
using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Domains.SystemManagement.Dtos;

/// <summary>
/// 角色模块保存与查询对象
/// </summary>
public sealed class RoleDto : BaseDto
{
    /// <summary>
    /// 数据范围
    /// </summary>
    public API.Domains.OrganizationManagement.Entities.DataScope DataScope { get; set; } = API.Domains.OrganizationManagement.Entities.DataScope.Self;
    /// <summary>
    /// 角色名称
    /// </summary>
    public string Name { get; set; } = "";
    /// <summary>
    /// 角色编码
    /// </summary>
    public string Code { get; set; } = "";
    /// <summary>
    /// 启用状态
    /// </summary>
    public bool Enabled { get; set; } = true;
}
