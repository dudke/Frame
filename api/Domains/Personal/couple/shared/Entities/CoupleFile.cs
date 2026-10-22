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
/// 附件只经情侣记录授权入口下载
/// </summary>
[SugarTable("personal_couple_file")]
public sealed class CoupleFile : BaseEntity
{
    /// <summary>
    /// 文件内容指纹 用于同一上传请求键的内容冲突检查
    /// </summary>
    [SugarColumn(Length = 64)] public string Fingerprint { get; set; } = "";
    /// <summary>
    /// 所属记录
    /// </summary>
    public long RecordId { get; set; }
    /// <summary>
    /// 私有存储键
    /// </summary>
    [SugarColumn(Length = 500)] public string StorageKey { get; set; } = "";
    /// <summary>
    /// 下载名称
    /// </summary>
    [SugarColumn(Length = 260)] public string Name { get; set; } = "";
    /// <summary>
    /// 实际大小
    /// </summary>
    public long Length { get; set; }
    /// <summary>
    /// 上传幂等标识
    /// </summary>
    [SugarColumn(Length = 36)] public string ClientRequestId { get; set; } = "";
}
