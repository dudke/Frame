// 页面路由 /personal/accounting/accounts
// 页面路由 /personal/accounting/categories
// 页面路由 /personal/accounting/currencies
// 页面路由 /personal/accounting/entries
// 页面路由 /personal/accounting/overview
// 页面路由 /personal/accounting/templates
// 页面路由 /personal/notes/entries
// 页面路由 /personal/notes/history
// 页面路由 /personal/notes/notebooks
using API.Domains.OrganizationManagement.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using API.Tools.Common;
using SqlSugar;

namespace API.Domains.Personal.Repositories;

/// <summary>
/// 个人空间查看对象来自对应查看他人按钮权限允许的启用账号范围
/// </summary>
/// <param name="connections">主库连接</param>
public sealed class PersonalViewerRepository(DatabaseConnections connections)
{
    /// <summary>
    /// 业务服务先校验查看他人按钮，此处只提供启用账号
    /// </summary>
    /// <returns>启用账号查询</returns>
    private ISugarQueryable<User> Members() => connections.Catalog.Queryable<User>().Where(x=>!x.IsDeleted && x.Enabled);

    /// <summary>
    /// 按钮权限通过后校验目标账号仍处于启用状态
    /// </summary>
    /// <param name="id">目标账号</param>
    /// <returns>账号是否可用</returns>
    public Task<bool> UserAvailableAsync(long id) => Members().Where(x => x.Id == id).AnyAsync();

    /// <summary>
    /// 分页搜索可用的查看对象 只返回标识和显示名称
    /// </summary>
    /// <param name="input">搜索及已选值回显</param>
    /// <returns>成员选项</returns>
    public async Task<DorpOption[]> MembersAsync(DorpQuery input)
    {
        var keyword = input.Keyword ?? "";
        var rows = await Members().WhereIF(input.Ids.Length > 0, x => input.Ids.Contains(x.Id))
            .WhereIF(keyword.Length > 0, x => x.DisplayName.Contains(keyword) || x.UserName.Contains(keyword))
            .OrderBy(x => x.UserName).OrderBy(x => x.Id).Select(x => new { x.Id, x.DisplayName, x.UserName })
            .ToPageListAsync(input.Page, input.PageSize);
        return rows.Select(x => new DorpOption(x.Id, x.Id.ToString(), string.IsNullOrWhiteSpace(x.DisplayName) ? x.UserName : x.DisplayName)).ToArray();
    }
}
