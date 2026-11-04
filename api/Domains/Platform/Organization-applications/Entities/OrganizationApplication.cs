// 页面路由 /platform/organization-applications
using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Platform.Entities;
/// <summary>
/// 主库组织申请和审核记录 申请表不接受平台管理员字段
/// </summary>
[SugarTable("org_application")]
public sealed class OrganizationApplication : BaseEntity
{
    /// <summary>是否使用已有账号申请。</summary>
    [SugarColumn(ColumnDescription = "已有账号", DefaultValue = "false")] public bool ExistingAccount { get; set; }
    /// <summary>
    /// 审核时保存的初始密码密文 不通过列表或字段接口公开
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    [SugarColumn(ColumnDescription = "受保护初始凭据", ColumnDataType = "text")] public string ProtectedInitialPassword { get; set; } = "";
    /// <summary>
    /// 申请组织名称
    /// </summary>
    [SugarColumn(ColumnDescription = "组织名称", Length = 100)] public string OrganizationName { get; set; } = "";
    /// <summary>
    /// 组织编码
    /// </summary>
    [SugarColumn(ColumnDescription = "组织编码", Length = 100)] public string OrganizationCode { get; set; } = "";
    /// <summary>
    /// 申请账号
    /// </summary>
    [SugarColumn(ColumnDescription = "申请账号", Length = 100)] public string UserName { get; set; } = "";
    /// <summary>
    /// 申请人姓名
    /// </summary>
    [SugarColumn(ColumnDescription = "申请人", Length = 100)] public string DisplayName { get; set; } = "";
    /// <summary>
    /// 已验证手机号
    /// </summary>
    [SugarColumn(ColumnDescription = "手机号", Length = 32)] public string Phone { get; set; } = "";
    /// <summary>
    /// pending processing approved rejected failed
    /// </summary>
    [SugarColumn(ColumnDescription = "审核状态", Length = 30)] public string Status { get; set; } = "pending";
    /// <summary>
    /// 审核说明
    /// </summary>
    [SugarColumn(ColumnDescription = "审核说明", Length = 500)] public string ReviewNote { get; set; } = "";
    /// <summary>
    /// 预留组织标识 支持审核中断恢复
    /// </summary>
    [SugarColumn(ColumnDescription = "新组织标识")] public long TargetOrganizationId { get; set; }
    /// <summary>
    /// 预留申请账号标识
    /// </summary>
    [SugarColumn(ColumnDescription = "申请账号标识")] public long OwnerUserId { get; set; }
    /// <summary>
    /// 审核时间
    /// </summary>
    [SugarColumn(ColumnDescription = "审核时间", IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? ReviewedAt { get; set; }
    /// <summary>
    /// 审核人
    /// </summary>
    [SugarColumn(ColumnDescription = "审核人", IsNullable = true)] public long? ReviewedBy { get; set; }
    /// <summary>
    /// pending simulated 或 sent
    /// </summary>
    [SugarColumn(ColumnDescription = "短信状态", Length = 30)] public string SmsStatus { get; set; } = "pending";
}
