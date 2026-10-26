using API.Domains.Configuration.Entities;
using SqlSugar;

namespace API.Common.Services;

/// <summary>
/// 共享空间实际使用的组织字典 默认值只用于首次补齐
/// </summary>
public static class CoupleDictionaryDefaults
{
    /// <summary>
    /// 补齐类型及条目 不覆盖修改或恢复软删除的数据
    /// </summary>
    /// <param name="db">当前组织数据库</param>
    /// <param name="organizationId">组织标识</param>
    /// <returns>初始化任务</returns>
    public static async Task SeedAsync(SqlSugarClient db, long organizationId)
    {
        var definitions = new (string Type, string Name, (string Code, string Name)[] Items)[]
        {
            ("visibility", "共享空间可见范围", [("private", "仅自己"), ("shared", "双方可见")]),
            ("period_visibility", "生理周期分享范围", [("none", "不分享"), ("dates", "仅分享日期"), ("detail", "分享完整记录")]),
            ("status", "共同计划状态", [("todo", "待开始"), ("doing", "进行中"), ("done", "已完成")]),
            ("flow", "生理周期经量", [("light", "较少"), ("medium", "适中"), ("heavy", "较多")]),
            ("mood", "生理周期心情", [("happy", "开心"), ("calm", "平静"), ("tired", "疲惫"), ("anxious", "焦虑"), ("irritable", "烦躁"), ("sad", "低落")]),
            ("priority", "共同心愿优先级", [("1", "优先安排"), ("2", "正常安排"), ("3", "随心安排")]),
            ("lifecycle", "时间胶囊状态", [("draft", "草稿"), ("sealed", "已封存"), ("withdrawn", "已撤回"), ("unlocked", "已解锁")]),
            ("interaction", "共享空间互动类型", [("answer", "回答"), ("skip", "跳过"), ("item", "清单条目"), ("rsvp", "日程确认")]),
            ("rsvp", "共同日程确认结果", [("accepted", "已接受"), ("rejected", "已拒绝")]),
            ("reminder_ahead", "共享空间提前提醒天数", [("0", "当天"), ("1", "提前1天"), ("3", "提前3天"), ("7", "提前7天"), ("14", "提前14天"), ("30", "提前30天")]),
            ("counter", "纪念日计时方式", [("countup", "正计时"), ("countdown", "倒计时")]),
            ("leap_policy", "农历闰月策略", [("normal", "按普通月"), ("skip", "跳过该年")]),
            ("short_policy", "特殊日期策略", [("last", "当月最后一天"), ("skip", "跳过该年")]),
            ("anniversary_category", "纪念日分类", [("met", "相识"), ("love", "恋爱"), ("date", "第一次约会"), ("engaged", "订婚"), ("married", "结婚"), ("custom", "自定义")]),
            ("wish_category", "共同心愿分类", [("travel", "想去"), ("food", "想吃"), ("watch", "想看"), ("activity", "想做"), ("custom", "自定义")]),
            ("event_category", "共同日程分类", [("date", "约会"), ("travel", "旅行"), ("home", "回家"), ("custom", "自定义")]),
            ("checklist_category", "共同清单分类", [("shopping", "购物"), ("luggage", "旅行行李"), ("housework", "家务"), ("preparation", "出门准备"), ("custom", "自定义")]),
            ("question_preset", "自由问答预设问题", [("happy", "最近哪件小事让你开心"), ("date", "下次约会想做什么"), ("understand", "有什么事情希望我更了解你"), ("year", "今年想一起完成什么"), ("memory", "你最喜欢我们的哪段回忆"), ("help", "今天有什么需要我帮忙的")]),
            ("kind", "共享日历记录类型", [("anniversary", "纪念日"), ("birthday", "生日"), ("event", "日程"), ("wish", "心愿"), ("period", "生理周期"), ("gift", "礼物计划"), ("capsule", "时间胶囊"), ("question", "自由问答"), ("checklist", "共同清单"), ("album", "回忆册"), ("profile", "个人档案")])
        };
        var types = (await db.Queryable<DictionaryType>().Where(x => x.OrganizationId == organizationId).Select(x => x.Code).ToListAsync()).ToHashSet();
        await db.Updateable<DictionaryType>().SetColumns(x => new DictionaryType { Category = "共享空间" })
            .Where(x => x.OrganizationId == organizationId && x.Code.StartsWith("couple_") && x.Category == "").ExecuteCommandAsync();
        // 只更新内置旧名称 保留用户自定义文案及字典编码
        await db.Updateable<DictionaryType>().SetColumns(x => new DictionaryType { Name = "自由问答预设问题" })
            .Where(x => x.OrganizationId == organizationId && x.Code == "couple_question_preset" && x.Name == "情侣问答预设问题").ExecuteCommandAsync();
        await db.Updateable<DictionaryItem>().SetColumns(x => new DictionaryItem { Name = "自由问答" })
            .Where(x => x.OrganizationId == organizationId && x.Type == "couple_kind" && x.Code == "question" && x.Name == "情侣问答").ExecuteCommandAsync();
        await db.Updateable<DictionaryItem>().SetColumns(x => new DictionaryItem { Name = "个人档案" })
            .Where(x => x.OrganizationId == organizationId && x.Type == "couple_kind" && x.Code == "profile" && x.Name == "共享档案").ExecuteCommandAsync();
        var existing = await db.Queryable<DictionaryItem>().Where(x => x.OrganizationId == organizationId && x.Type.StartsWith("couple_")).ToListAsync();
        var newTypes = new List<DictionaryType>(); var newItems = new List<DictionaryItem>();
        foreach (var definition in definitions)
        {
            var type = "couple_" + definition.Type;
            if (!types.Contains(type)) newTypes.Add(new DictionaryType { Code = type, Name = definition.Name, IsSystem = true, Category = "共享空间", OrganizationId = organizationId,
                Remark = "共享空间业务选项 可维护名称及分类 协议类型条目保留原编码" });
            var sort = 0;
            foreach (var item in definition.Items)
            {
                sort += 10;
                if (!existing.Any(x => x.Type == type && x.Code == item.Code))
                    newItems.Add(new DictionaryItem { Type = type, Code = item.Code, Name = item.Name, IsSystem = true, Sort = sort, OrganizationId = organizationId });
            }
        }
        if (newTypes.Count > 0) await db.Insertable(newTypes).ExecuteCommandAsync();
        if (newItems.Count > 0) await db.Insertable(newItems).ExecuteCommandAsync();
        var codes = definitions.Select(x => "couple_" + x.Type).ToArray();
        var required = definitions.SelectMany(x => x.Items.Select(item => ("couple_" + x.Type, item.Code))).ToHashSet();
        var ids = existing.Where(x => required.Contains((x.Type, x.Code)) && (!x.IsSystem || x.IsDeleted)).Select(x => x.Id).ToArray();
        await db.Updateable<DictionaryType>().SetColumns(x => new DictionaryType { IsSystem = true, IsDeleted = false })
            .Where(x => x.OrganizationId == organizationId && codes.Contains(x.Code) && (!x.IsSystem || x.IsDeleted)).ExecuteCommandAsync();
        if (ids.Length > 0) await db.Updateable<DictionaryItem>().SetColumns(x => new DictionaryItem { IsSystem = true, IsDeleted = false }).Where(x => ids.Contains(x.Id)).ExecuteCommandAsync();
    }
}
