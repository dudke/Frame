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
/// 全局情侣关系 邀请与已结束关系均保留审计
/// </summary>
[SugarTable("personal_couple")]
public sealed class CoupleRelationship : BaseEntity
{
    /// <summary>双方各自给对象设置的昵称。</summary>
    [SugarColumn(Length = 80, DefaultValue = "''")] public string FirstPartnerNickname { get; set; } = "";
    // 新增非空列需要数据库默认值，C# 初始化值不会用于既有记录。
    [SugarColumn(Length = 80, DefaultValue = "''")] public string SecondPartnerNickname { get; set; } = "";
    /// <summary>
    /// 在一起天数的日历时区 双方展示使用同一口径
    /// </summary>
    [SugarColumn(Length = 100)] public string TimeZone { get; set; } = "+8";
    /// <summary>
    /// 接受邀请的请求标识
    /// </summary>
    [SugarColumn(Length = 36)] public string AcceptedRequestId { get; set; } = "";
    /// <summary>
    /// 接受来源
    /// </summary>
    [SugarColumn(Length = 20)] public string AcceptedSource { get; set; } = "";
    /// <summary>受邀人接受邀请的时间 UTC。旧记录可能没有保存该时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)]
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? AcceptedAt { get; set; }
    /// <summary>
    /// 邀请人
    /// </summary>
    public long FirstUserId { get; set; }
    /// <summary>
    /// 指定接受人 凭据不能转给第三人
    /// </summary>
    public long SecondUserId { get; set; }
    /// <summary>
    /// pending active revoked ended
    /// </summary>
    [SugarColumn(Length = 12)] public string Status { get; set; } = "pending";
    /// <summary>
    /// 邀请有效期 UTC
    /// </summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime ExpiresAt { get; set; }
    /// <summary>
    /// 在一起日期 使用 ISO 日期文本
    /// </summary>
    [SugarColumn(Length = 10)] public string TogetherDate { get; set; } = "";
    /// <summary>
    /// 请求幂等键
    /// </summary>
    [SugarColumn(Length = 36)] public string ClientRequestId { get; set; } = "";
    /// <summary>
    /// 请求来源
    /// </summary>
    [SugarColumn(Length = 20)] public string Source { get; set; } = "web";
}
