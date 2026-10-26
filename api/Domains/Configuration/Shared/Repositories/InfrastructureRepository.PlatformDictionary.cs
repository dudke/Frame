using API.Domains.Configuration.Entities;
using API.Domains.Logs.Entities;
using API.Tools.Common;
namespace API.Domains.Configuration.Repositories;

public sealed partial class InfrastructureRepository
{
    public static bool IsPlatformDictionary(string code) => code.StartsWith("sys_", StringComparison.Ordinal) || code.StartsWith("personal_", StringComparison.Ordinal)
        || code.StartsWith("couple_", StringComparison.Ordinal) || code.StartsWith("generator_", StringComparison.Ordinal);
    public Task<List<DictionaryType>> PlatformDefinitionsAsync() => connections.Catalog.Queryable<DictionaryType>().Where(x => !x.IsDeleted && x.OrganizationId == 0 && x.Code != "note_label").ToListAsync();
    public Task<List<DictionaryItem>> PlatformItemsAsync(string type, bool includeDisabled) => connections.Catalog.Queryable<DictionaryItem>().Where(x => x.OrganizationId == 0 && x.Type == type && !x.IsDeleted)
        .WhereIF(!includeDisabled, x => x.Enabled).OrderBy(x => x.Sort).OrderBy(x => x.Code).ToListAsync();
    public async Task SavePlatformDefinitionAsync(DictionaryType input)
    {
        var db = connections.Catalog;
        var row = await db.Queryable<DictionaryType>().Where(x => x.OrganizationId == 0 && x.Code == input.Code).FirstAsync();
        if (row is { IsDeleted: true }) throw new BusinessException("字典类型不存在");
        if (row == null) { input.OrganizationId = 0; await db.Insertable(input).ExecuteCommandAsync(); return; }
        await db.Updateable<DictionaryType>().SetColumns(x => new DictionaryType { Name = input.Name, Remark = input.Remark, Category = input.Category, Enabled = input.Enabled, UpdatedAt = DateTime.UtcNow, UpdateByUserId = input.CreatedByUserId })
            .Where(x => x.Id == row.Id).ExecuteCommandAsync();
    }
    public async Task SavePlatformItemAsync(DictionaryItem input)
    {
        var db = connections.Catalog;
        var row = await db.Queryable<DictionaryItem>().Where(x => x.OrganizationId == 0 && x.Type == input.Type && x.Code == input.Code).FirstAsync();
        if (row is { IsDeleted: true }) throw new BusinessException("字典条目不存在");
        if (row == null) { input.OrganizationId = 0; await db.Insertable(input).ExecuteCommandAsync(); return; }
        await db.Updateable<DictionaryItem>().SetColumns(x => new DictionaryItem { Name = input.Name, Remark = input.Remark, Sort = input.Sort, Enabled = input.Enabled, UpdatedAt = DateTime.UtcNow, UpdateByUserId = input.CreatedByUserId })
            .Where(x => x.Id == row.Id).ExecuteCommandAsync();
    }
    public Task<int> InsertPlatformAuditAsync(BusinessAuditLog log) => connections.Catalog.Insertable(log).ExecuteCommandAsync();
    public async Task DeletePlatformAsync(string type, string? code, long actor)
    {
        var db=connections.Catalog;
        if (code == null)
        {
            var row=await db.Queryable<DictionaryType>().Where(x=>x.OrganizationId==0&&x.Code==type&&!x.IsDeleted).FirstAsync();
            if(row==null||row.IsSystem||await db.Queryable<DictionaryItem>().Where(x=>x.OrganizationId==0&&x.Type==type&&!x.IsDeleted).AnyAsync()) throw new BusinessException("请先删除该类型下的字典项，或确认类型仍然存在");
            await db.Updateable<DictionaryType>().SetColumns(x=>new DictionaryType{IsDeleted=true,UpdatedAt=DateTime.UtcNow,UpdateByUserId=actor}).Where(x=>x.Id==row.Id).ExecuteCommandAsync();
        }
        else
        {
            var row=await db.Queryable<DictionaryItem>().Where(x=>x.OrganizationId==0&&x.Type==type&&x.Code==code&&!x.IsDeleted).FirstAsync();
            if(row==null)return;
            if(row.IsSystem)throw new BusinessException("系统字典条目不能删除");
            await db.Updateable<DictionaryItem>().SetColumns(x=>new DictionaryItem{IsDeleted=true,UpdatedAt=DateTime.UtcNow,UpdateByUserId=actor}).Where(x=>x.Id==row.Id).ExecuteCommandAsync();
        }
    }
}
