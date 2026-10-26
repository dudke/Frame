// 页面路由 /personal/accounting/accounts
// 页面路由 /personal/accounting/categories
// 页面路由 /personal/accounting/currencies
// 页面路由 /personal/accounting/entries
// 页面路由 /personal/accounting/overview
// 页面路由 /personal/accounting/templates
// 页面路由 /personal/notes/entries
// 页面路由 /personal/notes/history
// 页面路由 /personal/notes/notebooks
using API.Authentication.Services;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;

namespace API.Domains.Personal.Repositories;

/// <summary>
/// 个人空间查看对象来自平台明确授予的账号读取范围，不继承组织成员资格。
/// </summary>
/// <param name="connections">主库连接</param>
/// <param name="current">当前身份和组织</param>
public sealed class PersonalAccessRepository(DatabaseConnections connections, CurrentUser current)
{
    /// <summary>
    /// 通过平台明确授权限定可选择的账号。
    /// </summary>
    /// <returns>仅包含当前组织账号的查询</returns>
    private ISugarQueryable<User> Members(string resource) => connections.Catalog.Queryable<User>().Where(x => !x.IsDeleted && x.Enabled
        && (x.Id == current.Id || SqlFunc.Subqueryable<API.Domains.Personal.Entities.PersonalReadGrant>()
            .Where(m => !m.IsDeleted && m.Enabled && m.ReaderUserId == current.Id && m.Resource == resource && m.OwnerUserId == x.Id).Any()));

    /// <summary>
    /// 校验查看对象仍在当前账号的平台授权范围内。
    /// </summary>
    /// <param name="id">目标账号</param>
    /// <returns>是否为当前组织成员</returns>
    public Task<bool> IsMemberAsync(long id, string resource) => Members(resource).Where(x => x.Id == id).AnyAsync();

    /// <summary>
    /// 分页搜索平台明确授权的查看对象，只返回标识和显示名称。
    /// </summary>
    /// <param name="input">搜索及已选值回显</param>
    /// <returns>成员选项</returns>
    public async Task<DorpOption[]> MembersAsync(DorpQuery input)
    {
        var keyword = input.Keyword ?? "";
        var rows = await Members(input.Consumer ?? "").WhereIF(input.Ids.Length > 0, x => input.Ids.Contains(x.Id))
            .WhereIF(keyword.Length > 0, x => x.DisplayName.Contains(keyword) || x.UserName.Contains(keyword))
            .OrderBy(x => x.UserName).OrderBy(x => x.Id).Select(x => new { x.Id, x.DisplayName, x.UserName })
            .ToPageListAsync(input.Page, input.PageSize);
        return rows.Select(x => new DorpOption(x.Id, x.Id.ToString(), string.IsNullOrWhiteSpace(x.DisplayName) ? x.UserName : x.DisplayName)).ToArray();
    }
}
