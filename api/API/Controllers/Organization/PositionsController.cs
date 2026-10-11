// 组织目录与独立数据库 HTTP 接口
using API.Common;
using API.Dtos;
using API.Entities;
using API.Infrastructure;
using API.Services;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;
/// <summary>
/// 岗位管理接口 继承统一 CRUD 导入导出
/// </summary>
/// <param name="service">模块业务服务</param>
[Route("api/positions")]
[ResourcePermission("positions")]
public sealed class PositionsController(ManagementService<Position, PositionDto> service) : BaseController<PositionDto>(service)
{
}
