// 页面路由 /system/users
using API.Authentication.Dtos;
using API.Common.Controllers;
using API.Common.Dtos;
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Services;
// 系统用户角色和菜单 HTTP 接口
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.SystemManagement.Controllers;
/// <summary>
/// 用户管理接口 继承统一 CRUD 导入导出
/// </summary>
/// <param name="service">模块业务服务</param>
/// <param name="authorization">关联授权服务</param>
[Route("api/users")]
[ResourcePermission("users")]
public sealed class UsersController(UserService service, AuthorizationService authorization) : BaseController<UserDto>(service)
{
    /// <summary>
    /// 已有账号加入所选组织 不重复创建共享账号
    /// </summary>
    /// <param name="input">账号与组织资料</param>
    /// <returns>加入结果</returns>
    [HttpPost("existing"), ResourceAction("create")]
    public async Task<ApiResponse<object>> AddExistingAsync(UserDto input)
    {
        await service.AddExistingAsync(input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 移出当前组织 保留账号与其他组织关系
    /// </summary>
    /// <param name="id">用户标识</param>
    /// <returns>移出结果</returns>
    [HttpDelete("{id:long}/membership"), ResourceAction("delete")]
    public async Task<ApiResponse<object>> RemoveMembershipAsync(long id)
    {
        await service.RemoveMembershipAsync(id);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 重置用户密码 并撤销用户所有会话
    /// </summary>
    /// <param name="id">用户标识</param>
    /// <param name="input">新密码</param>
    /// <returns>操作响应</returns>
    [HttpPut("{id:long}/password")]
    [Permission("users:reset-password")]
    public async Task<ApiResponse<object>> ResetPasswordAsync(long id, PasswordDto input)
    {
        await service.ResetPasswordAsync(id, input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 读取角色关联
    /// </summary>
    /// <param name="id">所属对象主键</param>
    /// <returns>关联标识集合</returns>
    [HttpGet("{id:long}/roles")]
    [Permission("users:assign-roles")]
    public async Task<ApiResponse<List<long>>> GetRolesAsync(long id)
        => ApiResponse<List<long>>.Create(HttpContext, await authorization.GetAsync("roles", id));
    /// <summary>
    /// 替换角色关联 空数组解除全部关联
    /// </summary>
    /// <param name="id">所属对象主键</param>
    /// <param name="input">关联标识集合</param>
    /// <returns>操作响应</returns>
    [HttpPut("{id:long}/roles")]
    [Permission("users:assign-roles")]
    public async Task<ApiResponse<object>> SetRolesAsync(long id, IdsDto input)
    {
        await authorization.SetAsync("roles", id, input.Ids);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 获取同组织授权选项
    /// </summary>
    /// <param name="id">所属对象</param>
    /// <returns>可选项</returns>
    [HttpGet("{id:long}/roles/options")]
    [Permission("users:assign-roles")]
    public async Task<ApiResponse<object>> OptionsAsync(long id) => ApiResponse<object>.Create(HttpContext, await authorization.OptionsAsync("roles", id));
}
