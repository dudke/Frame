using API.Common.Entities;
using SqlSugar;
namespace API.Authentication.Entities;
/// <summary>
/// 主库短信发送记录 正文加密保存 模拟发送与实际送达分别记录
/// </summary>
[SugarTable("auth_sms_dispatch")]
public sealed class SmsDispatch : BaseEntity
{
    /// <summary>
    /// 防止审核重试重复发送的业务键
    /// </summary>
    [SugarColumn(Length = 100)] public string EventKey { get; set; } = "";
    /// <summary>
    /// 接收手机号
    /// </summary>
    [SugarColumn(Length = 32)] public string Phone { get; set; } = "";
    /// <summary>
    /// 受服务器数据保护密钥加密的正文
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string ProtectedContent { get; set; } = "";
    /// <summary>
    /// simulated pending 或 sent
    /// </summary>
    [SugarColumn(Length = 30)] public string Status { get; set; } = "";
}
