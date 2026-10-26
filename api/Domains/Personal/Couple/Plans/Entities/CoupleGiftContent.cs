// 页面路由 /personal/couple/plans
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// gift 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_gift")]
public sealed class CoupleGiftContent : CoupleContent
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
    /// 地点文字 不进行距离推测
    /// </summary>
    [SugarColumn(Length = 300)] public string Location { get; set; } = "";
    /// <summary>
    /// 心愿链接
    /// </summary>
    [SugarColumn(Length = 1000)] public string Link { get; set; } = "";
    /// <summary>
    /// 预算下限
    /// </summary>
    [SugarColumn(Length = 18, DecimalDigits = 2)] public decimal MinimumBudget { get; set; }
    /// <summary>
    /// 预算上限或礼物预算
    /// </summary>
    [SugarColumn(Length = 18, DecimalDigits = 2)] public decimal MaximumBudget { get; set; }
    /// <summary>
    /// 礼物自动揭晓 UTC 与目标日期分开保存
    /// </summary>
    [SugarColumn(IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? RevealAtUtc { get; set; }
    /// <summary>
    /// todo doing done
    /// </summary>
    [SugarColumn(Length = 10)] public string Status { get; set; } = "todo";
}
