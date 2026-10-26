// 页面路由 /personal/couple/question
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// question 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_question")]
public sealed class CoupleQuestionContent : CoupleContent
{
    /// <summary>
    /// 事件或经期开始日期
    /// </summary>
    [SugarColumn(Length = 10)] public string Date { get; set; } = "";
    /// <summary>
    /// 类型或自定义分类
    /// </summary>
    [SugarColumn(Length = 60)] public string Category { get; set; } = "custom";
    /// <summary>
    /// todo doing done
    /// </summary>
    [SugarColumn(Length = 10)] public string Status { get; set; } = "todo";
}
