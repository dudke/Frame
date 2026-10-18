using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Common.Dtos;

/// <summary>
/// 公共 DTO 审计字段由服务端设置
/// </summary>
public class BaseDto
{
    /// <summary>
    /// 主键
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; }
    /// <summary>
    /// 最后修改用户 由服务端从已验证的身份赋值
    /// </summary>
    public long? UpdateByUserId { get; set; }
    /// <summary>
    /// 最后修改时间
    /// </summary>
    public DateTime? UpdatedAt { get; set; }
    /// <summary>
    /// 所属组织
    /// </summary>
    public long? OrganizationId { get; set; }
}
