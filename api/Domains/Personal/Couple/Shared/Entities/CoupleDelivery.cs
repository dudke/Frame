// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/home
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
// 页面路由 /personal/couple/reminders
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// 已发送提醒账本 固定消息标识支持跨数据库失败重试
/// </summary>
[SugarTable("personal_couple_delivery")]
[SugarIndex("ux_couple_delivery_key", nameof(DeliveryKey), OrderByType.Asc, true)]
public sealed class CoupleDelivery : BaseEntity
{
    /// <summary>投递内容。</summary>
    [SugarColumn(ColumnDataType = "text", DefaultValue = "''")] public string Content { get; set; } = "";
    /// <summary>已读时间。</summary>
    [SugarColumn(IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? ReadAt { get; set; }
    /// <summary>
    /// 消息已入组织库 失败重试继续使用账本的雪花标识
    /// </summary>
    public bool Sent { get; set; }
    /// <summary>
    /// 记录 收件人 事件日期 提前天数组成的稳定业务键
    /// </summary>
    [SugarColumn(Length = 160)] public string DeliveryKey { get; set; } = "";
    /// <summary>
    /// 收件人
    /// </summary>
    public long UserId { get; set; }
    /// <summary>
    /// 记录标识
    /// </summary>
    public long RecordId { get; set; }
}
