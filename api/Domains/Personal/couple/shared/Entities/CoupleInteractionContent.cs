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
/// 互动共用正文与回复字段
/// </summary>
public abstract class CoupleInteractionContent : BaseEntity
{
    /// <summary>
    /// 正文或条目名称
    /// </summary>
    [SugarColumn(ColumnDataType = "text")] public string Text { get; set; } = "";
    /// <summary>
    /// 备注或回复
    /// </summary>
    [SugarColumn(Length = 1000)] public string Notes { get; set; } = "";
}
