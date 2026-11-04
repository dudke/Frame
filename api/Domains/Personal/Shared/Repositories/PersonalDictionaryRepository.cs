using API.Domains.Personal.Entities;
using API.Domains.Configuration.Entities;
using API.Domains.Personal.Couple.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Personal.Repositories;

/// <summary>个人字典数据访问</summary>
/// <param name="connections">数据库连接集合。</param>
public sealed class PersonalDictionaryRepository(DatabaseConnections connections)
{
    /// <summary>个人字典：检查用户能否维护共享空间字典。</summary>
    /// <param name="space">共享空间标识。</param>
    /// <param name="user">用户标识。</param>
    /// <returns>操作结果。</returns>
    public Task<bool> CanMaintainSpaceAsync(long space, long user) => connections.Catalog.Queryable<CoupleRelationship>().Where(x => x.Id == space && !x.IsDeleted && x.Status == "active" && (x.FirstUserId == user || x.SecondUserId == user)).AnyAsync();
    /// <summary>个人字典：保存数据。</summary>
    /// <param name="type">类型。</param>
    /// <param name="input">请求数据。</param>
    /// <param name="user">用户标识。</param>
    public async Task SaveAsync(string type, API.Domains.Personal.Dtos.PersonalDictionaryInput input, long user)
    {
        var owner = input.SpaceId ?? user; var scope = input.SpaceId == null ? "account" : "space";
        var db = connections.Catalog;
        var row = await db.Queryable<PersonalDictionaryItem>().Where(x => x.Type == type && x.Code == input.Code && x.Scope == scope && x.OwnerId == owner).FirstAsync();
        if (input.Action == "create" && row != null)
        {
            if(!row.IsDeleted && row.Name==input.Name.Trim() && row.Enabled==input.Enabled && row.Sort==input.Sort)return;
            throw new BusinessException("字典编码已存在");
        }
        if (row == null)
        {
            if (input.Action != "create") throw new BusinessException("字典条目不存在");
            await db.Insertable(new PersonalDictionaryItem { Scope = scope, OwnerId = owner, Type = type, Code = input.Code, Name = input.Name.Trim(), Enabled = input.Enabled, Sort = input.Sort, CreatedByUserId = user }).ExecuteCommandAsync();
        }
        else
        {
            if (row.IsDeleted) throw new BusinessException("字典条目不存在");
            await db.Updateable<PersonalDictionaryItem>().SetColumns(x => new PersonalDictionaryItem { Name = input.Name.Trim(), Enabled = input.Enabled, Sort = input.Sort, UpdatedAt = DateTime.UtcNow, UpdateByUserId = user }).Where(x => x.Id == row.Id).ExecuteCommandAsync();
        }
    }
    /// <summary>个人字典：查询个人字典项。</summary>
    /// <param name="type">类型。</param>
    /// <param name="user">用户标识。</param>
    /// <param name="space">共享空间标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<List<PersonalDictionaryItem>> ItemsAsync(string type, long user, long? space = null)
    {
        var db = connections.Catalog;
        var scope = space == null ? "account" : "space";
        var owner = space ?? user;
        return await db.Queryable<PersonalDictionaryItem>().Where(x => !x.IsDeleted && x.Type == type && x.Scope == scope && x.OwnerId == owner).OrderBy(x => x.Sort).ToListAsync();
    }
    /// <summary>个人字典：读取字典下拉选项。</summary>
    /// <param name="type">类型。</param>
    /// <param name="user">用户标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public async Task<DorpOption[]> OptionsAsync(string type, long user, DorpQuery input)
    {
        long? space = null;
        if (type.StartsWith("couple_", StringComparison.Ordinal))
            space = (await connections.Catalog.Queryable<CoupleRelationship>().Where(x => !x.IsDeleted && x.Status == "active" && (x.FirstUserId == user || x.SecondUserId == user)).FirstAsync())?.Id;
        var personal = await ItemsAsync(type, user, space);
        var defaults = await connections.Catalog.Queryable<DictionaryItem>().Where(x => !x.IsDeleted && x.OrganizationId == 0 && x.Type == type && x.Enabled
            && SqlFunc.Subqueryable<DictionaryType>().Where(t => !t.IsDeleted && t.Enabled && t.OrganizationId == 0 && t.Code == x.Type).Any()).OrderBy(x => x.Sort).ToListAsync();
        var overrides = personal.Select(x => x.Code).ToHashSet();
        var rows = defaults.Where(x => !overrides.Contains(x.Code)).Select(x => new DorpOption(x.Id, x.Code, x.Name))
            .Concat(personal.Where(x => x.Enabled).Select(x => new DorpOption(x.Id, x.Code, x.Name)));
        var keyword = input.Keyword ?? "";
        return rows.Where(x => (input.Ids.Length == 0 || input.Ids.Contains(x.Id)) && (string.IsNullOrEmpty(input.Code) || x.Code == input.Code)
            && (keyword.Length == 0 || x.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase) || x.Code.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
            .Skip((input.Page - 1) * input.PageSize).Take(input.PageSize).ToArray();
    }
}
