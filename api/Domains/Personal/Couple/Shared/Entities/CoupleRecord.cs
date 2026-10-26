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
/// 情侣空间记录 所有共同内容绑定创建时的关系 不转移给新伴侣
/// </summary>
[SugarTable("personal_couple_record")]
[SugarIndex("ix_couple_record_owner", nameof(CreatedByUserId), OrderByType.Asc, nameof(OrganizationId), OrderByType.Asc)]
public sealed class CoupleRecord : BaseEntity
{
    /// <summary>
    /// 业务明细已迁移 旧正文仅作为历史快照保留
    /// </summary>
    [SugarColumn(DefaultValue = "false")] public bool ContentMigrated { get; set; }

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
    /// 旧版正文历史快照 新写入固定为空对象 运行时装载类型明细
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
