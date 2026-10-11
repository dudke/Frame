// 系统用户角色和菜单 HTTP 接口
using API.Common;
using API.Dtos;
using API.Entities;
using API.Infrastructure;
using API.Services;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;
/// <summary>
/// 菜单管理接口 继承统一 CRUD 导入导出
/// </summary>
/// <param name="service">模块业务服务</param>
[Route("api/menus")]
[ResourcePermission("menus")]
public sealed class MenusController(ManagementService<Menu, MenuDto> service) : BaseController<MenuDto>(service)
{
}
