using SqlSugar;
using System.Text.Json.Serialization;

namespace API.Entities;

/// <summary>
/// 组织邮件服务器配置 密码加密持久化
/// </summary>
[SugarTable("sys_mail_account")]
[SugarIndex("ux_mail_account_code", nameof(Code), OrderByType.Asc, true)]
public sealed class MailAccount : BaseEntity
{
    /// <summary>
    /// 编码
    /// </summary>
    [SugarColumn(ColumnDescription = "编码", Length = 40)] public string Code { get; set; } = "default";
    /// <summary>
    /// 主机
    /// </summary>
    [SugarColumn(ColumnDescription = "主机", Length = 200)] public string Host { get; set; } = "";
    /// <summary>
    /// 端口
    /// </summary>
    [SugarColumn(ColumnDescription = "端口")] public int Port { get; set; } = 587;
    /// <summary>
    /// 加密方式
    /// </summary>
    [SugarColumn(ColumnDescription = "加密方式", Length = 40)] public string Security { get; set; } = "StartTls";
    /// <summary>
    /// 发件人
    /// </summary>
    [SugarColumn(ColumnDescription = "发件人", Length = 200)] public string From { get; set; } = "";
    /// <summary>
    /// 登录账号
    /// </summary>
    [SugarColumn(ColumnDescription = "登录账号", Length = 200)] public string UserName { get; set; } = "";
    /// <summary>
    /// 加密凭据 使用数据保护服务加密保存 接口不返回原值
    /// </summary>
    [JsonIgnore, SugarColumn(ColumnDescription = "加密凭据", ColumnDataType = "text")] public string ProtectedPassword { get; set; } = "";
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")] public bool Enabled { get; set; }
}
