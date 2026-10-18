using API.Common.Controllers;
using API.Common.Dtos;
using API.Domains.OrganizationManagement.Dtos;
using API.Domains.OrganizationManagement.Services;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.OrganizationManagement.Controllers;

/// <summary>
/// 组织成员及目标组织角色管理
/// </summary>
/// <param name="service">对应模块业务服务</param>
/// <param name="authorization">角色权限维护服务</param>
[Route("api/organization-members")]
[ResourcePermission("organization-members")]
public sealed class OrganizationMembersController(OrganizationMemberService service, AuthorizationService authorization)
    : BaseController<OrganizationMemberDto>(service)
{
    /// <summary>
    /// 读取成员角色
    /// </summary>
    /// <param name="id">成员标识</param>
    /// <returns>角色标识</returns>
    [HttpGet("{id:long}/roles")]
    [ResourceAction("assign-roles")]
    public async Task<ApiResponse<List<long>>> RolesAsync(long id)
    {
        await service.RequireManagementAsync();
        return ApiResponse<List<long>>.Create(HttpContext, await authorization.GetAsync("roles", (await service.GetAsync(id)).UserId));
    }
    /// <summary>
    /// 保存成员在目标组织的角色
    /// </summary>
    /// <param name="id">成员标识</param>
    /// <param name="input">角色标识</param>
    /// <returns>保存结果</returns>
    [HttpPut("{id:long}/roles")]
    [ResourceAction("assign-roles")]
    public async Task<ApiResponse<object>> SetRolesAsync(long id, IdsDto input)
    {
        await service.RequireManagementAsync();
        await authorization.SetAsync("roles", (await service.GetAsync(id)).UserId, input.Ids);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 同组织角色选项
    /// </summary>
    /// <param name="id">成员标识</param>
    /// <returns>角色选项</returns>
    [HttpGet("{id:long}/roles/options")]
    [ResourceAction("assign-roles")]
    public async Task<ApiResponse<object>> OptionsAsync(long id)
    {
        await service.RequireManagementAsync();
        return ApiResponse<object>.Create(HttpContext, await authorization.OptionsAsync("roles", (await service.GetAsync(id)).UserId));
    }
}
