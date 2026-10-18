using SqlSugar;
namespace API.Common.Entities;
/// <summary>
/// 短期提交指纹 不保存请求正文或凭据
/// </summary>
[SugarTable("sys_request_submission")]
[SugarIndex("ux_submission_fingerprint", nameof(Fingerprint), OrderByType.Asc, true)]
[SugarIndex("ix_submission_expiry", nameof(ExpiresAt), OrderByType.Asc)]
public sealed class RequestSubmission : BaseEntity
{
    /// <summary>
    /// 账号组织接口及参数的摘要
    /// </summary>
    [SugarColumn(ColumnDescription = "提交指纹", Length = 64)] public string Fingerprint { get; set; } = "";
    /// <summary>
    /// 在途租约或成功后的短期拒绝窗口
    /// </summary>
    [SugarColumn(ColumnDescription = "提交租约到期时间", ColumnDataType = "timestamp with time zone")] public DateTime ExpiresAt { get; set; }
}
