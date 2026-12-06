// 页面路由 /personal/accounting/accounts
// 页面路由 /personal/accounting/categories
// 页面路由 /personal/accounting/currencies
// 页面路由 /personal/accounting/entries
// 页面路由 /personal/accounting/overview
// 页面路由 /personal/accounting/templates
using API.Domains.Personal.Dtos;
using API.Authentication.Services;
using API.Common.Entities;
using API.Common.Repositories;
using API.Domains.Personal.Entities;
using API.Domains.Personal.Repositories;

namespace API.Domains.Personal.Services;

/// <summary>
/// 为各账号补齐通用收支分类和币种
/// </summary>
/// <param name="repository">本人边界仓储</param>
/// <param name="unit">组织事务</param>
/// <param name="current">当前身份</param>
/// <param name="reader">只读查看对象</param>
public sealed class AccountingDefaultsService(AccountingRepository repository, DatabaseUnitOfWork unit, CurrentUser current, PersonalReadService reader)
{
    /// <summary>
    /// 请求内复用初始化结果
    /// </summary>
    private Task<AccountingProfile>? pending;
    private const int CategoryDefaultsVersion = 4;
    /// <summary>
    /// 常用分类定义 不预设个人预算
    /// </summary>
    internal static readonly (string Kind, string Name, string[] Children)[] Definitions =
    [
        ("expense", "餐饮", ["早餐", "午餐", "晚餐", "夜宵", "零食", "饮料", "咖啡奶茶", "水果", "外卖", "聚餐", "买菜", "粮油调味"]),
        ("expense", "购物", ["生活用品", "电子产品", "服饰鞋包", "美妆护肤", "家居用品", "母婴用品", "数码配件", "家用电器", "文具", "运动装备"]),
        ("expense", "交通", ["公交地铁", "打车", "加油", "停车费", "通行费", "火车机票", "车辆保养", "共享单车", "租车", "车险"]),
        ("expense", "居住", ["房租", "房贷", "物业费", "水费", "电费", "燃气费", "宽带通讯", "手机话费", "家具家装", "搬家"]),
        ("expense", "娱乐", ["电影演出", "游戏", "会员订阅", "运动健身", "旅游出游", "酒店住宿", "景点门票", "兴趣爱好"]),
        ("expense", "医疗健康", ["看病挂号", "药品", "体检", "保健用品", "牙科", "眼镜", "医疗保险"]),
        ("expense", "人情往来", ["礼金红包", "请客", "送礼", "孝敬家人", "转给别人"]),
        ("expense", "教育学习", ["书籍资料", "课程培训", "考试报名", "学习用品", "学费", "职业认证"]),
        ("expense", "家庭宠物", ["宠物食品", "宠物医疗", "宠物用品", "家政清洁", "维修服务"]),
        ("expense", "其他支出", ["手续费", "罚款", "其他支出"]),
        ("income", "劳动收入", ["工资", "奖金", "补贴津贴", "兼职收入", "加班费", "劳务收入", "经营收入"]),
        ("income", "投资收益", ["利息", "分红", "投资盈利", "租金收入"]),
        ("income", "人情收入", ["别人转账", "红包", "礼金"]),
        ("income", "其他收入", ["彩票", "报销", "退款", "二手出售", "中奖收入", "其他收入"])
    ];
    internal static bool IsDefaultCategory(AccountingCategory category, AccountingCategory? parent) =>
        category.SharedSpaceId is null && Definitions.Any(definition => definition.Kind == category.Kind &&
            (category.ParentId is null ? definition.Name == category.Name
                : parent is not null && parent.ParentId is null &&
                  definition.Name == parent.Name && definition.Children.Contains(category.Name)));
    /// <summary>
    /// 确保默认数据只建立一次 请求内不重复执行
    /// </summary>
    /// <returns>个人默认账户配置</returns>
    public Task<AccountingProfile> EnsureAsync() => pending ??= ReadAsync();
    /// <summary>
    /// 已初始化的只读请求不进入写事务 仅首次初始化才申请本人锁
    /// </summary>
    /// <returns>已有配置或初始化结果</returns>
    private async Task<AccountingProfile> ReadAsync()
    {
        var profile = await repository.Owned<AccountingProfile>().FirstAsync();
        if (reader.ViewingOthers) return profile ?? new AccountingProfile();
        return profile is not null && profile.DefaultsVersion >= CategoryDefaultsVersion ? profile : await InitializeAsync();
    }
    /// <summary>
    /// 按本人事务锁补齐初始数据 后续修改或删除不再覆盖
    /// </summary>
    /// <returns>初始化标记</returns>
    private Task<AccountingProfile> InitializeAsync() => unit.ExecuteAsync(async () =>
    {
        var profile = await repository.Owned<AccountingProfile>(true).FirstAsync();
        if (profile is not null && profile.DefaultsVersion >= CategoryDefaultsVersion) return profile;
        var currencies = await repository.Owned<AccountingCurrency>(true).ToListAsync();
        var missing = AccountingCurrencies.Options.Where(option => currencies.All(x => x.Code != option.Code))
            .Select(option => Create(new AccountingCurrency { Code = option.Code, Name = option.Name, Decimals = option.Decimals, ExchangeRate = option.ExchangeRate })).ToList();
        if (missing.Count > 0) await repository.InsertManyAsync(missing);
        var existing = await repository.Owned<AccountingCategory>().Where(x => x.SharedSpaceId == null).OrderBy(x => x.CreatedAt).OrderBy(x => x.Id).ToListAsync();
        var added = new List<AccountingCategory>();
        foreach (var definition in Definitions)
        {
            var parent = existing.FirstOrDefault(x => x.ParentId == null && x.Kind == definition.Kind && x.Name == definition.Name);
            if (parent is null)
            {
                parent = Create(new AccountingCategory { Name = definition.Name, Kind = definition.Kind });
                added.Add(parent); existing.Add(parent);
            }
            foreach (var name in definition.Children)
            {
                if (existing.Any(x => x.ParentId == parent.Id && x.Kind == definition.Kind && x.Name == name)) continue;
                var child = Create(new AccountingCategory { Name = name, Kind = definition.Kind, ParentId = parent.Id });
                added.Add(child); existing.Add(child);
            }
        }
        if (added.Count > 0) await repository.InsertManyAsync(added);
        if (profile is null)
        {
            profile = Create(new AccountingProfile { DefaultsVersion = CategoryDefaultsVersion });
            await repository.InsertAsync(profile);
        }
        else
        {
            var version = profile.UpdatedAt;
            profile.DefaultsVersion = CategoryDefaultsVersion;
            profile.UpdatedAt = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);
            profile.UpdateByUserId = current.Id;
            await repository.UpdateAsync(profile, version);
        }
        return profile;
    }, "accounting:platform", catalog: true);
    /// <summary>
    /// 为初始记录设置微秒精度审计和当前归属
    /// </summary>
    /// <typeparam name="T">记账实体</typeparam>
    /// <param name="row">初始业务内容</param>
    /// <returns>受本人边界约束的实体</returns>
    private T Create<T>(T row) where T : BaseEntity
    {
        row.OrganizationId = null; row.CreatedByUserId = current.Id; row.UpdateByUserId = current.Id;
        row.CreatedAt = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc); row.UpdatedAt = row.CreatedAt; return row;
    }
}
