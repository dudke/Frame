using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>孕期档案与每周记录，复用共享记录的权限、修订和幂等校验。</summary>
[SugarTable("personal_couple_pregnancy")]
public sealed class CouplePregnancyContent : CoupleContent
{
    /// <summary>末次月经开始日期。</summary>
    [SugarColumn(Length = 10)] public string Date { get; set; } = "";
    /// <summary>预产期，可按产检结果调整。</summary>
    [SugarColumn(Length = 10)] public string EndDate { get; set; } = "";
    /// <summary>零表示孕期档案，1–42 表示对应孕周的记录。</summary>
    public int PregnancyWeek { get; set; }
    /// <summary>每周记录所属档案，雪花 ID 保存为字符串。</summary>
    [SugarColumn(Length = 20)] public string PregnancyId { get; set; } = "";
}
