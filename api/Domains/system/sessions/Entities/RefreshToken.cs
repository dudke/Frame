// 页面路由 /system/sessions
using API.Common.Entities;
using SqlSugar;

namespace API.Authentication.Entities;

/// <summary>
/// 刷新令牌
/// </summary>
[SugarTable("auth_refresh_token", TableDescription = "刷新令牌")]
[SugarIndex("ux_auth_refresh_token_hash", nameof(TokenHash), OrderByType.Asc, true)]
public sealed class RefreshToken : BaseEntity
{
    /// <summary>
    /// 登录会话标识
    /// </summary>
    [SugarColumn(ColumnDescription = "登录会话标识")]
    public long SessionId { get; set; }
    /// <summary>
    /// 令牌摘要
    /// </summary>
    [SugarColumn(ColumnDescription = "令牌摘要", Length = 64)]
    public string TokenHash { get; set; } = "";
    /// <summary>
    /// 令牌到期时间
    /// </summary>
    [SugarColumn(ColumnDescription = "令牌到期时间", ColumnDataType = "timestamp with time zone")]
    public DateTime ExpiresAt { get; set; }
    /// <summary>
    /// 令牌使用时间
    /// </summary>
    [SugarColumn(ColumnDescription = "令牌使用时间", IsNullable = true, ColumnDataType = "timestamp with time zone")]
    public DateTime? ConsumedAt { get; set; }
}
