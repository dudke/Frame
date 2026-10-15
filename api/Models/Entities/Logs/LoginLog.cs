using SqlSugar;

namespace API.Entities;

/// <summary>
/// 登录日志
/// </summary>
[SugarTable("log_login_log", TableDescription = "登录日志")]
public sealed class LoginLog : BaseEntity
{
    [SugarColumn(ColumnDescription = "浏览器与设备", Length = 1000, DefaultValue = "''")]
    public string UserAgent { get; set; } = "";
    [SugarColumn(ColumnDescription = "登录方式", Length = 40, DefaultValue = "'密码登录'")]
    public string LoginMethod { get; set; } = "密码登录";
    [SugarColumn(ColumnDescription = "请求链路", Length = 200, DefaultValue = "''")]
    public string TraceId { get; set; } = "";
    /// <summary>
    /// 用户标识
    /// </summary>
    [SugarColumn(ColumnDescription = "用户标识", IsNullable = true)]
    public long? UserId { get; set; }
    /// <summary>
    /// 登录账号
    /// </summary>
    [SugarColumn(ColumnDescription = "登录账号", Length = 100)]
    public string UserName { get; set; } = "";
    /// <summary>
    /// 客户端地址
    /// </summary>
    [SugarColumn(ColumnDescription = "客户端地址", Length = 100)]
    public string ClientIp { get; set; } = "";
    /// <summary>
    /// 成功标记
    /// </summary>
    [SugarColumn(ColumnDescription = "成功标记")]
    public bool IsSuccess { get; set; }
    /// <summary>
    /// 结果说明
    /// </summary>
    [SugarColumn(ColumnDescription = "结果说明", Length = 200)]
    public string Reason { get; set; } = "";
}
