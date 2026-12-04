// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/home
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
// 页面路由 /personal/couple/reminders
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Personal.Couple.Dtos;

/// <summary>
/// 解除关系前验证当前账号密码。
/// </summary>
public sealed class CoupleUnbindInput
{
    /// <summary>操作人的当前账号密码，仅用于本次验证。</summary>
    [Required, StringLength(128)] public string Password { get; set; } = "";
}

/// <summary>接受邀请的来源及重试标识。</summary>
public sealed class CoupleActionInput
{
    /// <summary>
    /// 接受请求标识
    /// </summary>
    [Required, StringLength(36)] public string ClientRequestId { get; set; } = "";
    /// <summary>
    /// 客户端来源
    /// </summary>
    [Required, StringLength(20)] public string Source { get; set; } = "web";
}

/// <summary>
/// 邀请明确指定本组织现有用户
/// </summary>
public sealed class CoupleInviteInput
{
    [StringLength(80)] public string? PartnerNickname { get; set; }
    /// <summary>
    /// 日期计算时区 沿用项目时区编码
    /// </summary>
    [Required, StringLength(100)] public string TimeZone { get; set; } = "+8";
    /// <summary>
    /// 接受人标识
    /// </summary>
    public long UserId { get; set; }
    /// <summary>
    /// 在一起日期
    /// </summary>
    [Required, StringLength(10)] public string TogetherDate { get; set; } = "";
    /// <summary>
    /// 请求标识
    /// </summary>
    [Required, StringLength(36)] public string ClientRequestId { get; set; } = "";
    /// <summary>
    /// 请求来源
    /// </summary>
    [Required, StringLength(20)] public string Source { get; set; } = "web";
}

/// <summary>
/// 情侣资料及事件统一传输模型 日期使用 ISO 文本 农历独立月日
/// </summary>
public sealed class CoupleInput
{
    [Required, MaxLength(100)] public CoupleEyeRecord[] EyeRecords { get; set; } = [];
    /// <summary>记录不足时使用的通常月经周期。</summary>
    [Range(15, 60)] public int CycleLength { get; set; } = 28;
    /// <summary>零为孕期档案，1–42 为每周记录。</summary>
    [Range(0, 42)] public int PregnancyWeek { get; set; }
    /// <summary>每周记录所属孕期档案。</summary>
    [StringLength(20)] public string PregnancyId { get; set; } = "";
    /// <summary>
    /// 地点文字 不进行距离推测
    /// </summary>
    [StringLength(300)] public string Location { get; set; } = "";
    /// <summary>
    /// 全天日程 使用 Date 与 EndDate
    /// </summary>
    public bool AllDay { get; set; } = true;
    /// <summary>
    /// 定时日程开始 UTC
    /// </summary>
    public DateTime? StartsAtUtc { get; set; }
    /// <summary>
    /// 定时日程结束 UTC
    /// </summary>
    public DateTime? EndsAtUtc { get; set; }
    /// <summary>
    /// 邀请伴侣确认日程
    /// </summary>
    public bool RequireConfirmation { get; set; }
    /// <summary>
    /// 预算下限
    /// </summary>
    [Range(typeof(decimal), "0", "999999999")] public decimal MinimumBudget { get; set; }
    /// <summary>
    /// 预算上限或礼物预算
    /// </summary>
    [Range(typeof(decimal), "0", "999999999")] public decimal MaximumBudget { get; set; }
    /// <summary>
    /// 礼物自动揭晓 UTC 与目标日期分开保存
    /// </summary>
    public DateTime? RevealAtUtc { get; set; }
    /// <summary>
    /// 胶囊未来解锁 UTC
    /// </summary>
    public DateTime? UnlockAtUtc { get; set; }
    /// <summary>
    /// 回忆册收录标识 按数组顺序展示
    /// </summary>
    [MaxLength(100)] public string[] SelectedIds { get; set; } = [];
    /// <summary>
    /// 记录标题；个人档案不使用此字段
    /// </summary>
    [StringLength(120)] public string Title { get; set; } = "";
    /// <summary>
    /// 事件或经期开始日期
    /// </summary>
    [StringLength(10)] public string Date { get; set; } = "";
    /// <summary>
    /// 经期结束日期或心愿完成日期
    /// </summary>
    [StringLength(10)] public string EndDate { get; set; } = "";
    /// <summary>
    /// 类型或自定义分类
    /// </summary>
    [StringLength(60)] public string Category { get; set; } = "custom";
    /// <summary>
    /// 备注或档案内容
    /// </summary>
    [StringLength(4000)] public string Notes { get; set; } = "";
    /// <summary>档案独立头像；旧客户端省略时保留原值。</summary>
    [StringLength(90000)] public string? AvatarData { get; set; }
    /// <summary>口味。</summary>
    [StringLength(300)] public string Taste { get; set; } = "";
    /// <summary>
    /// 忌口
    /// </summary>
    [StringLength(300)] public string Avoid { get; set; } = "";
    /// <summary>
    /// 过敏信息 仅在本人主动分享后伴侣可读
    /// </summary>
    [StringLength(300)] public string Allergies { get; set; } = "";
    /// <summary>
    /// 衣服尺码
    /// </summary>
    [StringLength(100)] public string Clothing { get; set; } = "";
    /// <summary>
    /// 鞋码
    /// </summary>
    [StringLength(100)] public string Shoe { get; set; } = "";
    /// <summary>
    /// 喜好
    /// </summary>
    [StringLength(500)] public string Preferences { get; set; } = "";
    /// <summary>
    /// 礼物线索
    /// </summary>
    [StringLength(500)] public string GiftClues { get; set; } = "";
    /// <summary>
    /// 共享级别
    /// </summary>
    [Required, StringLength(12)] public string Visibility { get; set; } = "shared";
    /// <summary>
    /// 每年重复
    /// </summary>
    public bool Annual { get; set; }
    /// <summary>
    /// countup countdown
    /// </summary>
    [StringLength(12)] public string Counter { get; set; } = "countdown";
    /// <summary>
    /// 百天 千天 周年提醒
    /// </summary>
    public bool Milestones { get; set; }
    /// <summary>
    /// 农历生日
    /// </summary>
    public bool Lunar { get; set; }
    /// <summary>
    /// 农历月份
    /// </summary>
    public int Month { get; set; } = 1;
    /// <summary>
    /// 农历日
    /// </summary>
    public int Day { get; set; } = 1;
    /// <summary>
    /// 闰月生日
    /// </summary>
    public bool LeapMonth { get; set; }
    /// <summary>
    /// 无闰月时 normal 或 skip
    /// </summary>
    [StringLength(10)] public string LeapPolicy { get; set; } = "normal";
    /// <summary>
    /// 无对应日期时 last 或 skip
    /// </summary>
    [StringLength(10)] public string ShortPolicy { get; set; } = "last";
    /// <summary>
    /// 经量 light medium heavy
    /// </summary>
    [StringLength(10)] public string Flow { get; set; } = "medium";
    /// <summary>
    /// 疼痛程度 零至十
    /// </summary>
    [Range(0, 10)] public int Pain { get; set; }
    /// <summary>
    /// 经期心情
    /// </summary>
    [StringLength(120)] public string Mood { get; set; } = "";
    /// <summary>
    /// 心愿链接
    /// </summary>
    [StringLength(1000)] public string Link { get; set; } = "";
    /// <summary>
    /// 心愿优先级
    /// </summary>
    [Range(1, 3)] public int Priority { get; set; } = 2;
    /// <summary>
    /// todo doing done
    /// </summary>
    [StringLength(10)] public string Status { get; set; } = "todo";
    /// <summary>
    /// 提醒开关
    /// </summary>
    public bool Reminder { get; set; }
    /// <summary>
    /// 提前天数 含零表示当天
    /// </summary>
    public int[] AheadDays { get; set; } = [0];
    /// <summary>
    /// 本地提醒时间 HH:mm
    /// </summary>
    [StringLength(5)] public string ReminderTime { get; set; } = "09:00";
    /// <summary>
    /// 项目 UTC 偏移或 IANA 时区
    /// </summary>
    [StringLength(100)] public string TimeZone { get; set; } = "+8";
    /// <summary>
    /// 同时提醒伴侣 必须符合分享级别
    /// </summary>
    public bool RemindBoth { get; set; }
    /// <summary>
    /// 请求来源
    /// </summary>
    [Required, StringLength(20)] public string Source { get; set; } = "web";
    /// <summary>
    /// 创建幂等键
    /// </summary>
    [Required, StringLength(36)] public string ClientRequestId { get; set; } = "";
    /// <summary>
    /// 编辑原修订号
    /// </summary>
    public int Revision { get; set; }
}

/// <summary>
/// 互动与清单条目的写入边界 作者及父记录由服务器维护
/// </summary>
public sealed class CoupleInteractionInput
{
    /// <summary>
    /// 确认日程时校验看到的父记录版本
    /// </summary>
    public int ParentRevision { get; set; }
    /// <summary>
    /// 正文或条目名称
    /// </summary>
    [StringLength(2000)] public string Text { get; set; } = "";
    /// <summary>
    /// 回应文字或条目备注
    /// </summary>
    [StringLength(1000)] public string Notes { get; set; } = "";
    /// <summary>
    /// 清单负责人 空值表示未分配
    /// </summary>
    public long? AssigneeId { get; set; }
    /// <summary>
    /// 条目截止日期
    /// </summary>
    [StringLength(10)] public string DueDate { get; set; } = "";
    /// <summary>
    /// 条目完成状态
    /// </summary>
    public bool Done { get; set; }
    /// <summary>
    /// 条目排序
    /// </summary>
    [Range(0, 10000)] public int Sort { get; set; }
    /// <summary>
    /// 原修订号
    /// </summary>
    public int Revision { get; set; }
    /// <summary>
    /// 请求标识
    /// </summary>
    [Required, StringLength(36)] public string ClientRequestId { get; set; } = "";
    /// <summary>
    /// 来源
    /// </summary>
    [Required, StringLength(20)] public string Source { get; set; } = "web";
}

/// <summary>一次左右眼检查；视力按所用记法原样记录，散光使用屈光度。</summary>
public sealed class CoupleEyeRecord
{
    [Required, StringLength(10)] public string Date { get; set; } = "";
    [StringLength(20)] public string LeftVision { get; set; } = "";
    [StringLength(20)] public string RightVision { get; set; } = "";
    [Range(typeof(decimal), "-20", "20")] public decimal? LeftAstigmatism { get; set; }
    [Range(typeof(decimal), "-20", "20")] public decimal? RightAstigmatism { get; set; }
}
