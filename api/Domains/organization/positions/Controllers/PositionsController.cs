// 页面路由 /organization/positions
using API.Common.Controllers;
using API.Common.Services;
using API.Domains.OrganizationManagement.Dtos;
using API.Domains.OrganizationManagement.Entities;
// 组织目录与独立数据库 HTTP 接口
using API.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.OrganizationManagement.Controllers;
/// <summary>
/// 岗位管理接口 继承统一 CRUD 导入导出
/// </summary>
/// <param name="service">模块业务服务</param>
[Route("api/positions")]
[ResourcePermission("positions")]
public sealed class PositionsController(ManagementService<Position, PositionDto> service) : BaseController<PositionDto>(service)
{
}
