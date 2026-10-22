// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// 问答 日程确认及清单条目 均通过父记录重新授权
/// </summary>
[SugarTable("personal_couple_interaction")]
[SugarIndex("ix_couple_interaction_parent", nameof(RecordId), OrderByType.Asc)]
public sealed class CoupleInteraction : BaseEntity
{
    /// <summary>
    /// 业务明细已迁移 旧正文仅作为历史快照保留
    /// </summary>
    [SugarColumn(DefaultValue = "false")] public bool ContentMigrated { get; set; }

    /// <summary>
    /// 创建请求指纹用于拆表后的幂等核对
    /// </summary>
    [SugarColumn(Length = 64, DefaultValue = "''")] public string RequestFingerprint { get; set; } = "";
    /// <summary>
    /// 父记录
    /// </summary>
    public long RecordId { get; set; }
    /// <summary>
    /// answer skip rsvp item
    /// </summary>
    [SugarColumn(Length = 12)] public string Kind { get; set; } = "";
    /// <summary>
    /// 旧版互动历史快照 新写入固定为空对象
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
