// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/home
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
// 页面路由 /personal/couple/reminders
using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Entities;

namespace API.Domains.Personal.Couple.Services;

/// <summary>
/// 生命周期可见性 供读取 文件和后台提醒共用
/// </summary>
public static class CouplePolicy
{
    /// <summary>已归入原空间的记录默认共享，只有问题保留私人范围。</summary>
    public static bool Shared(CoupleRecord row) => row.CoupleId != 0 && row.Kind != "memo" && (row.Kind != "question" || row.Visibility == "shared");
    /// <summary>
    /// 礼物是否已达到揭晓条件 不包含关系授权
    /// </summary>
    /// <param name="row">记录</param>
    /// <returns>可揭晓</returns>
    public static bool Revealed(CoupleRecord row) => row.RevealedAt is not null || CoupleService.Content(row).RevealAtUtc is DateTime date && date <= DateTime.UtcNow;
    /// <summary>
    /// 伴侣能否知道记录存在 调用方另行校验关系和分享
    /// </summary>
    /// <param name="row">记录</param>
    /// <returns>可见存在</returns>
    public static bool Visible(CoupleRecord row) => row.Kind switch
    {
        "gift" => Revealed(row), "capsule" => row.Lifecycle == "sealed", _ => true
    };
    /// <summary>
    /// 接收者是否可读胶囊正文 必须同时有有效原关系
    /// </summary>
    /// <param name="row">记录</param>
    /// <returns>正文可读</returns>
    public static bool Body(CoupleRecord row) => row.Kind != "capsule" || row.Lifecycle == "sealed"
        && CoupleService.Content(row).UnlockAtUtc is DateTime date && date <= DateTime.UtcNow;
    /// <summary>
    /// 返回经过分享和生命周期裁剪的内容 禁止用原载荷执行搜索
    /// </summary>
    /// <param name="row">记录</param>
    /// <param name="mine">本人</param>
    /// <returns>安全内容</returns>
    public static CoupleInput Project(CoupleRecord row, bool mine)
    {
        var input = CoupleService.Content(row);
        if (!mine && !Body(row)) return new CoupleInput { Title = "时间胶囊", UnlockAtUtc = input.UnlockAtUtc, Visibility = "shared", TimeZone = "UTC" };
        if (row.Kind != "question") input.Visibility = row.Kind == "period" ? "detail" : "shared";
        return input;
    }
}
