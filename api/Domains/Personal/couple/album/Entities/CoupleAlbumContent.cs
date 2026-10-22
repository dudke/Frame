// 页面路由 /personal/couple/album
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Couple.Entities;

/// <summary>
/// album 独立业务明细 主键与记录索引一致
/// </summary>
[SugarTable("personal_couple_album")]
public sealed class CoupleAlbumContent : CoupleContent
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
    /// 回忆册收录标识 按数组顺序展示
    /// </summary>
    [SugarColumn(IsJson = true, ColumnDataType = "text")] public string[] SelectedIds { get; set; } = [];
}
