// 页面路由 /platform/organization-applications
using System.ComponentModel.DataAnnotations;
namespace API.Domains.Platform.Dtos;
/// <summary>
/// 公开组织申请 不创建组织 不接受平台管理员标记和密码
/// </summary>
public sealed class OrganizationApplicationInput
{
    /// <summary>
    /// 组织名称
    /// </summary>
    [Required, StringLength(100)] public string OrganizationName { get; set; } = "";
    /// <summary>
    /// 唯一组织编码
    /// </summary>
    [Required, StringLength(100)] public string OrganizationCode { get; set; } = "";
    /// <summary>
    /// 审核后创建的账号
    /// </summary>
    [Required, StringLength(100)] public string UserName { get; set; } = "";
    /// <summary>
    /// 申请人姓名
    /// </summary>
    [Required, StringLength(100)] public string DisplayName { get; set; } = "";
    /// <summary>
    /// 申请人手机号
    /// </summary>
    [Required, StringLength(32)] public string Phone { get; set; } = "";
    /// <summary>
    /// 短信请求标识
    /// </summary>
    [Required, StringLength(30)] public string ChallengeId { get; set; } = "";
    /// <summary>
    /// 手机验证码
    /// </summary>
    [Required, StringLength(20)] public string Code { get; set; } = "";
}
/// <summary>
/// 审核申请
/// </summary>
/// <param name="Approve">是否通过</param>
/// <param name="Note">审核说明</param>
public sealed record OrganizationApplicationReview(bool Approve, [StringLength(500)] string Note = "");
/// <summary>已有账号提交组织申请的数据</summary>
/// <param name="OrganizationName">组织名称。</param>
/// <param name="OrganizationCode">组织编码。</param>
/// <param name="Phone">手机号码。</param>
/// <param name="ChallengeId">验证请求标识。</param>
/// <param name="Code">业务编码。</param>
public sealed record ExistingOrganizationApplicationInput([Required, StringLength(100)] string OrganizationName,
    [Required, StringLength(100)] string OrganizationCode, [Required, StringLength(32)] string Phone,
    [Required, StringLength(30)] string ChallengeId, [Required, StringLength(20)] string Code);
