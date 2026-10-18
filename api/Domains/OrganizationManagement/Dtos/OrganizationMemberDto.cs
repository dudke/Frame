using API.Common.Dtos;
namespace API.Domains.OrganizationManagement.Dtos;

/// <summary>
/// 组织成员管理 不包含共享账号密码和平台管理员标记
/// </summary>
public sealed class OrganizationMemberDto : BaseDto
{
    /// <summary>
    /// 账号标识 由后端按登录名确定
    /// </summary>
    public long UserId { get; set; }
    /// <summary>
    /// 已存在的共享登录账号
    /// </summary>
    public string UserName { get; set; } = "";
    /// <summary>
    /// 所属部门
    /// </summary>
    public long? DepartmentId { get; set; }
    /// <summary>
    /// 所属岗位
    /// </summary>
    public long? PositionId { get; set; }
    /// <summary>
    /// 导入时按当前组织的部门编码匹配 未提供则保持已有归属
    /// </summary>
    [System.ComponentModel.DisplayName("部门编码")]
    public string? DepartmentCode { get; set; }
    /// <summary>
    /// 导入时按当前组织的岗位编码匹配 未提供则保持已有归属
    /// </summary>
    [System.ComponentModel.DisplayName("岗位编码")]
    public string? PositionCode { get; set; }
    /// <summary>
    /// 组织管理资格
    /// </summary>
    public bool IsOrganizationAdministrator { get; set; }
    /// <summary>
    /// 成员状态
    /// </summary>
    public bool Enabled { get; set; } = true;
}
