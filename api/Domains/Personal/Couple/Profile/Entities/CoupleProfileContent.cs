// 页面路由 /personal/couple/profile
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// profile 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_profile")]
public sealed class CoupleProfileContent : CoupleContent
{
    /// <summary>个人档案头像。</summary>
    [SugarColumn(ColumnDataType = "text", DefaultValue = "''")] public string AvatarData { get; set; } = "";
    /// <summary>左右眼检查历史。</summary>
    [SugarColumn(IsJson = true, ColumnDataType = "text", DefaultValue = "'[]'")] public API.Domains.Personal.Couple.Dtos.CoupleEyeRecord[] EyeRecords { get; set; } = [];
    /// <summary>
    /// 口味
    /// </summary>
    [SugarColumn(Length = 300)] public string Taste { get; set; } = "";
    /// <summary>
    /// 忌口
    /// </summary>
    [SugarColumn(Length = 300)] public string Avoid { get; set; } = "";
    /// <summary>
    /// 过敏信息 仅在本人主动分享后伴侣可读
    /// </summary>
    [SugarColumn(Length = 300)] public string Allergies { get; set; } = "";
    /// <summary>
    /// 衣服尺码
    /// </summary>
    [SugarColumn(Length = 100)] public string Clothing { get; set; } = "";
    /// <summary>
    /// 鞋码
    /// </summary>
    [SugarColumn(Length = 100)] public string Shoe { get; set; } = "";
    /// <summary>
    /// 喜好
    /// </summary>
    [SugarColumn(Length = 500)] public string Preferences { get; set; } = "";
    /// <summary>
    /// 礼物线索
    /// </summary>
    [SugarColumn(Length = 500)] public string GiftClues { get; set; } = "";
}
