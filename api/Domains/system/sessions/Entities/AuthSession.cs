// 页面路由 /system/sessions
using API.Common.Entities;
using SqlSugar;

namespace API.Authentication.Entities;

/// <summary>
/// 登录会话
/// </summary>
[SugarTable("auth_session", TableDescription = "登录会话")]
public sealed class AuthSession : BaseEntity
{
    /// <summary>
    /// 客户端类型 旧会话归入网页端 重新登录后按实际端记录
    /// </summary>
    [SugarColumn(ColumnDescription = "客户端类型", Length = 30, DefaultValue = "'web'")]
    public string ClientType { get; set; } = "web";
    /// <summary>
    /// 用户标识
    /// </summary>
    [SugarColumn(ColumnDescription = "用户标识")]
    public long UserId { get; set; }
    /// <summary>
    /// 会话到期时间
    /// </summary>
    [SugarColumn(ColumnDescription = "会话到期时间", ColumnDataType = "timestamp with time zone")]
    public DateTime ExpiresAt { get; set; }
}
