using API.Common.Services;
using API.Domains.Personal.Entities;
using API.Domains.Personal.Couple.Entities;
using API.Infrastructure;
using SqlSugar;
namespace API.Domains.Personal.Repositories;

/// <summary>组织通用文件接口不得绕过个人或空间记录的授权入口 包含软删除及未迁移附件</summary>
public sealed class PersonalFileBoundaryRepository(DatabaseConnections connections, OrganizationContext organization)
{
    /// <summary>个人文件边界：判断文件键是否属于个人文件边界。</summary>
    /// <param name="key">存储键。</param>
    /// <returns>操作结果。</returns>
    public bool Contains(string key)
    {
        bool Referenced(SqlSugarClient db) =>
            db.DbMaintenance.IsAnyTable("personal_note_attachment",false) && db.Queryable<NoteAttachment>().Where(x => x.StorageKey == key).Any()
            || db.DbMaintenance.IsAnyTable("personal_accounting_attachment",false) && db.Queryable<AccountingAttachment>().Where(x => x.StorageKey == key).Any()
            || db.DbMaintenance.IsAnyTable("personal_couple_file",false) && db.Queryable<CoupleFile>().Where(x => x.StorageKey == key).Any();
        return key.StartsWith("personal/",StringComparison.OrdinalIgnoreCase) || Referenced(connections.Catalog)
            || organization.Id != null && Referenced(connections.Tenant);
    }
}
