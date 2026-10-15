using API.Entities;
using SqlSugar;
namespace API.Services;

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
        foreach (var row in new[] {
            new SystemConfig { Code = "ui:system-name", Name = "系统名称", Value = "Frame", Remark = "显示在侧栏顶部和浏览器标题；保存后当前组织立即生效。", OrganizationId = organizationId },
            new SystemConfig { Code = "ui:welcome-message", Name = "工作台欢迎语", Value = "欢迎使用管理工作台", Remark = "显示在工作台问候语下方；保存后当前组织立即生效。", OrganizationId = organizationId },
            new SystemConfig { Code = "notifications:popup-enabled", Name = "通知弹窗提醒", Value = "true", Remark = "开启时收到新通知会弹窗；关闭后仍保存消息、更新角标，可在通知中心查看。", OrganizationId = organizationId }
        })
            await db.Ado.ExecuteCommandAsync("""
                INSERT INTO sys_config (id,created_at,is_deleted,organization_id,code,name,value,remark)
                VALUES (@Id,@CreatedAt,false,@OrganizationId,@Code,@Name,@Value,@Remark) ON CONFLICT (code) DO NOTHING
                """, new { row.Id, row.CreatedAt, row.OrganizationId, row.Code, row.Name, row.Value, row.Remark });
        // 迁移既有条目 不改动其类型编码或条目主键
        var legacy = await db.Queryable<DictionaryItem>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId)
            .GroupBy(x => x.Type).Select(x => x.Type).ToListAsync();
        foreach (var code in legacy.Append(BuiltInDictionaryType.NotificationCategory.Code()).Distinct())
        {
            var row = new DictionaryType { Code = code, Name = code == BuiltInDictionaryType.NotificationCategory.Code() ? "通知类别" : code,
                Remark = code == BuiltInDictionaryType.NotificationCategory.Code() ? "用于通知发送表单的类别下拉框；停用条目后不能用于新通知，历史通知保留。" : "由已有字典项迁移，可编辑中文名称和用途说明。", OrganizationId = organizationId };
            await db.Ado.ExecuteCommandAsync("""
                INSERT INTO sys_dictionary_type (id,created_at,is_deleted,organization_id,code,name,remark,enabled)
                VALUES (@Id,@CreatedAt,false,@OrganizationId,@Code,@Name,@Remark,true) ON CONFLICT (code) DO NOTHING
                """, new { row.Id, row.CreatedAt, row.OrganizationId, row.Code, row.Name, row.Remark });
        }
        foreach (var (code, name, sort) in new[] { ("system", "系统消息", 10), ("business", "业务提醒", 20), ("todo", "待办提醒", 30) })
        {
            var row = new DictionaryItem { Code = code, Name = name, Type = BuiltInDictionaryType.NotificationCategory.Code(), OrganizationId = organizationId, Sort = sort };
            await db.Ado.ExecuteCommandAsync("""
                INSERT INTO sys_dictionary (id,created_at,is_deleted,organization_id,type,code,name,remark,sort,enabled)
                VALUES (@Id,@CreatedAt,false,@OrganizationId,@Type,@Code,@Name,'',@Sort,true) ON CONFLICT (type,code) DO NOTHING
                """, new { row.Id, row.CreatedAt, row.OrganizationId, row.Type, row.Code, row.Name, row.Sort });
        }
    }
}
