// 页面路由 /organization/positions
using API.Common.Dtos;
using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Domains.OrganizationManagement.Dtos;

/// <summary>
/// 岗位模块保存与查询对象
/// </summary>
public sealed class PositionDto : BaseDto
{
    /// <summary>
    /// 岗位名称
    /// </summary>
    public string Name { get; set; } = "";
    /// <summary>
    /// 岗位编码
    /// </summary>
    public string Code { get; set; } = "";
    /// <summary>
    /// 启用状态
    /// </summary>
    public bool Enabled { get; set; } = true;
}
