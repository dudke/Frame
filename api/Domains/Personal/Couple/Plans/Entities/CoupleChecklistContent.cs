// 页面路由 /personal/couple/plans
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// checklist 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_checklist")]
public sealed class CoupleChecklistContent : CoupleContent
{
    /// <summary>
    /// 事件或经期开始日期
    /// </summary>
    [SugarColumn(Length = 10)] public string Date { get; set; } = "";
    /// <summary>
    /// 经期结束日期或心愿完成日期
    /// </summary>
    [SugarColumn(Length = 10)] public string EndDate { get; set; } = "";
    /// <summary>
    /// 类型或自定义分类
    /// </summary>
    [SugarColumn(Length = 60)] public string Category { get; set; } = "custom";
    /// <summary>
    /// todo doing done
    /// </summary>
    [SugarColumn(Length = 10)] public string Status { get; set; } = "todo";
}
