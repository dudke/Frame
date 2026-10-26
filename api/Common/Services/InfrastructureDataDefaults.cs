using API.Domains.Configuration.Entities;
using SqlSugar;
namespace API.Common.Services;

/// <summary>
/// 组织基础数据补齐 保留已有值与用户删除记录
/// </summary>
public static class InfrastructureDataDefaults
{
    /// <summary>
    /// 已接入界面的内置配置键
    /// </summary>
    public static readonly string[] ConfigCodes = ["ui:system-name", "ui:welcome-message", "notifications:popup-enabled"];
    /// <summary>
    /// 同步旧字典类型并新增实际使用的通知类别字典
    /// </summary>
    public static async Task SeedAsync(SqlSugarClient db, long organizationId)
    {
        await CoupleDictionaryDefaults.SeedAsync(db, organizationId);
        // 调用方持有组织初始化事务锁 只补齐不存在的业务键 不恢复用户删除的数据
        var configCodes = (await db.Queryable<SystemConfig>().Where(x => x.OrganizationId == organizationId).Select(x => x.Code).ToListAsync()).ToHashSet();
        var typeCodes = (await db.Queryable<DictionaryType>().Where(x => x.OrganizationId == organizationId).Select(x => x.Code).ToListAsync()).ToHashSet();
        var itemCodes = (await db.Queryable<DictionaryItem>().Where(x => x.OrganizationId == organizationId
            && x.Type == BuiltInDictionaryType.NotificationCategory.Code()).Select(x => x.Code).ToListAsync()).ToHashSet();
        foreach (var row in new[] {
            new SystemConfig { Code = "ui:system-name", Name = "系统名称", Value = "Frame", Remark = "显示在侧栏顶部和浏览器标题；保存后当前组织立即生效。", OrganizationId = organizationId },
            new SystemConfig { Code = "ui:welcome-message", Name = "工作台欢迎语", Value = "欢迎使用管理工作台", Remark = "显示在工作台问候语下方；保存后当前组织立即生效。", OrganizationId = organizationId },
            new SystemConfig { Code = "notifications:popup-enabled", Name = "通知弹窗提醒", Value = "true", Remark = "开启时收到新通知会弹窗；关闭后仍保存消息、更新角标，可在通知中心查看。", OrganizationId = organizationId }
        })
            if (!configCodes.Contains(row.Code)) await db.Insertable(row).ExecuteCommandAsync();
        // 迁移既有条目 不改动其类型编码或条目主键
        var legacy = await db.Queryable<DictionaryItem>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId)
            .GroupBy(x => x.Type).Select(x => x.Type).ToListAsync();
        foreach (var code in legacy.Append(BuiltInDictionaryType.NotificationCategory.Code()).Distinct())
        {
            var row = new DictionaryType { Code = code, Category = code == "note_label" ? "个人空间" : code.StartsWith("couple_") ? "共享空间" : "公共", Name = code == BuiltInDictionaryType.NotificationCategory.Code() ? "通知类别" : code,
                Remark = code == BuiltInDictionaryType.NotificationCategory.Code() ? "用于通知发送表单的类别下拉框；停用条目后不能用于新通知，历史通知保留。" : "由已有字典项迁移，可编辑中文名称和用途说明。", OrganizationId = organizationId };
            if (!typeCodes.Contains(row.Code)) await db.Insertable(row).ExecuteCommandAsync();
        }
        // 已有便签专用字典归入个人空间 通知等通用字典保持公共分类
        await db.Updateable<DictionaryType>().SetColumns(x => new DictionaryType { Category = "个人空间" })
            .Where(x => x.OrganizationId == organizationId && x.Code == "note_label" && x.Category == "").ExecuteCommandAsync();
        await db.Updateable<DictionaryType>().SetColumns(x => new DictionaryType { Category = "公共" })
            .Where(x => x.OrganizationId == organizationId && x.Category == "").ExecuteCommandAsync();
        foreach (var (code, name, sort) in new[] { ("system", "系统消息", 10), ("business", "业务提醒", 20), ("todo", "待办提醒", 30) })
        {
            var row = new DictionaryItem { Code = code, Name = name, Type = BuiltInDictionaryType.NotificationCategory.Code(), OrganizationId = organizationId, Sort = sort };
            if (!itemCodes.Contains(row.Code)) await db.Insertable(row).ExecuteCommandAsync();
        }
        await SystemDictionaryDefaults.SeedAsync(db, organizationId);
    }
}
