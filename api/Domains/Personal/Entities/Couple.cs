using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 全局情侣关系 邀请与已结束关系均保留审计
/// </summary>
[SugarTable("personal_couple")]
public sealed class Couple : BaseEntity
{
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

/// <summary>
/// 情侣空间记录 所有共同内容绑定创建时的关系 不转移给新伴侣
/// </summary>
[SugarTable("personal_couple_record")]
[SugarIndex("ix_couple_record_owner", nameof(CreatedByUserId), OrderByType.Asc, nameof(OrganizationId), OrderByType.Asc)]
public sealed class CoupleRecord : BaseEntity
{
    /// <summary>
    /// 创建请求原始内容摘要 不受服务端日期派生字段影响
    /// </summary>
    [SugarColumn(Length = 64, DefaultValue = "''")] public string RequestFingerprint { get; set; } = "";
    /// <summary>
    /// 胶囊状态由专用业务动作维护
    /// </summary>
    [SugarColumn(Length = 16, DefaultValue = "''")] public string Lifecycle { get; set; } = "";
    /// <summary>
    /// 手动揭晓的服务器时间
    /// </summary>
    [SugarColumn(IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? RevealedAt { get; set; }
    /// <summary>
    /// anniversary birthday period wish profile memo
    /// </summary>
    [SugarColumn(Length = 16)] public string Kind { get; set; } = "";
    /// <summary>
    /// 个人记录为零 共同记录固定关系标识
    /// </summary>
    public long CoupleId { get; set; }
    /// <summary>
    /// none dates detail 经期专用 其余为 private shared
    /// </summary>
    [SugarColumn(Length = 12)] public string Visibility { get; set; } = "private";
    /// <summary>
    /// 已校验的业务内容 不直接序列化给伴侣
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string Payload { get; set; } = "{}";
    /// <summary>
    /// 创建幂等键 软删除后仍占用
    /// </summary>
    [SugarColumn(Length = 36)] public string ClientRequestId { get; set; } = "";
    /// <summary>
    /// 来源
    /// </summary>
    [SugarColumn(Length = 20)] public string Source { get; set; } = "web";
    /// <summary>
    /// 修订号 用于并发更新与发送快照校验
    /// </summary>
    public int Revision { get; set; } = 1;
}

/// <summary>
/// 评论 回应 问答及清单条目 均通过父记录重新授权
/// </summary>
[SugarTable("personal_couple_interaction")]
[SugarIndex("ix_couple_interaction_parent", nameof(RecordId), OrderByType.Asc)]
public sealed class CoupleInteraction : BaseEntity
{
    /// <summary>
    /// 父记录
    /// </summary>
    public long RecordId { get; set; }
    /// <summary>
    /// comment reaction answer skip rsvp exclude item
    /// </summary>
    [SugarColumn(Length = 12)] public string Kind { get; set; } = "";
    /// <summary>
    /// 经验证的互动内容
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string Payload { get; set; } = "{}";
    /// <summary>
    /// 并发修订号
    /// </summary>
    public int Revision { get; set; } = 1;
    /// <summary>
    /// 幂等创建标识
    /// </summary>
    [SugarColumn(Length = 36)] public string ClientRequestId { get; set; } = "";
}

/// <summary>
/// 附件只经情侣记录授权入口下载
/// </summary>
[SugarTable("personal_couple_file")]
public sealed class CoupleFile : BaseEntity
{
    /// <summary>
    /// 文件内容指纹 用于同一上传请求键的内容冲突检查
    /// </summary>
    [SugarColumn(Length = 64)] public string Fingerprint { get; set; } = "";
    /// <summary>
    /// 所属记录
    /// </summary>
    public long RecordId { get; set; }
    /// <summary>
    /// 私有存储键
    /// </summary>
    [SugarColumn(Length = 500)] public string StorageKey { get; set; } = "";
    /// <summary>
    /// 下载名称
    /// </summary>
    [SugarColumn(Length = 260)] public string Name { get; set; } = "";
    /// <summary>
    /// 实际大小
    /// </summary>
    public long Length { get; set; }
    /// <summary>
    /// 上传幂等标识
    /// </summary>
    [SugarColumn(Length = 36)] public string ClientRequestId { get; set; } = "";
}

/// <summary>
/// 已发送提醒账本 固定消息标识支持跨数据库失败重试
/// </summary>
[SugarTable("personal_couple_delivery")]
[SugarIndex("ux_couple_delivery_key", nameof(DeliveryKey), OrderByType.Asc, true)]
public sealed class CoupleDelivery : BaseEntity
{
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
