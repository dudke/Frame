// 页面路由 /personal/couple/capsule
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// capsule 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_capsule")]
public sealed class CoupleCapsuleContent : CoupleContent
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
    /// 胶囊未来解锁 UTC
    /// </summary>
    [SugarColumn(IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? UnlockAtUtc { get; set; }
}
