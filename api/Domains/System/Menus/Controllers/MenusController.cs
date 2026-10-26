// 页面路由 /system/menus
using API.Common.Controllers;
using API.Common.Services;
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Entities;
// 系统用户角色和菜单 HTTP 接口
using API.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.SystemManagement.Controllers;
/// <summary>
/// 菜单管理接口 继承统一 CRUD 导入导出
/// </summary>
/// <param name="service">模块业务服务</param>
[Route("api/menus")]
[ResourcePermission("menus")]
public sealed class MenusController(ManagementService<Menu, MenuDto> service) : BaseController<MenuDto>(service)
{
}
