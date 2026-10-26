// 页面路由 /system/roles
using API.Common.Controllers;
using API.Common.Dtos;
using API.Common.Services;
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Entities;
using API.Domains.SystemManagement.Services;
// 系统用户角色和菜单 HTTP 接口
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.SystemManagement.Controllers;
/// <summary>
/// 角色管理接口 继承统一 CRUD 导入导出
/// </summary>
/// <param name="service">模块业务服务</param>
/// <param name="authorization">关联授权服务</param>
[Route("api/roles")]
[ResourcePermission("roles")]
public sealed class RolesController(ManagementService<Role, RoleDto> service, AuthorizationService authorization) : BaseController<RoleDto>(service)
{
    /// <summary>
    /// 读取菜单关联
    /// </summary>
    /// <param name="id">所属对象主键</param>
    /// <returns>关联标识集合</returns>
    [HttpGet("{id:long}/menus")]
    [Permission("roles:assign-menus")]
    public async Task<ApiResponse<List<long>>> GetMenusAsync(long id)
        => ApiResponse<List<long>>.Create(HttpContext, await authorization.GetAsync("menus", id));
    /// <summary>
    /// 替换菜单关联 空数组解除全部关联
    /// </summary>
    /// <param name="id">所属对象主键</param>
    /// <param name="input">关联标识集合</param>
    /// <returns>操作响应</returns>
    [HttpPut("{id:long}/menus")]
    [Permission("roles:assign-menus")]
    public async Task<ApiResponse<object>> SetMenusAsync(long id, IdsDto input)
    {
        await authorization.SetAsync("menus", id, input.Ids);
        return ApiResponse<object>.Create(HttpContext, null);
    }

    /// <summary>
    /// 获取同组织授权选项
    /// </summary>
    /// <param name="id">所属对象</param>
    /// <returns>可选项</returns>
    [HttpGet("{id:long}/menus/options")]
    [Permission("roles:assign-menus")]
    public async Task<ApiResponse<object>> OptionsAsync(long id) => ApiResponse<object>.Create(HttpContext, await authorization.OptionsAsync("menus", id));
}
