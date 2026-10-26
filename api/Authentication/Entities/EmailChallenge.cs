using API.Common.Entities;
using SqlSugar;
namespace API.Authentication.Entities;
/// <summary>
/// 主库一次性邮箱验证 绑定用途和操作人 不保存明文验证码
/// </summary>
[SugarTable("auth_email_challenge")]
public sealed class EmailChallenge : BaseEntity
{
    /// <summary>
    /// 目标邮箱地址
    /// </summary>
    [SugarColumn(Length = 254)] public string Email { get; set; } = "";
    /// <summary>
    /// 验证用途
    /// </summary>
    [SugarColumn(Length = 40)] public string Purpose { get; set; } = "";
    /// <summary>
    /// 验证码摘要
    /// </summary>
    [SugarColumn(Length = 64)] public string CodeHash { get; set; } = "";
    /// <summary>
    /// 验证到期时间
    /// </summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime ExpiresAt { get; set; }
    /// <summary>
    /// 已校验失败次数
    /// </summary>
    public int Attempts { get; set; }
    /// <summary>
    /// 一次性消费时间
    /// </summary>
    [SugarColumn(IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? ConsumedAt { get; set; }
}
