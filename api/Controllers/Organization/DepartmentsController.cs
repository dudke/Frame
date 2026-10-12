using API.Dtos;
using API.Entities;
using API.Infrastructure;
using API.Services;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// 组织内部部门管理 复用 CRUD 查询及导入导出
/// </summary>
/// <param name="service">部门业务</param>
[Route("api/departments")]
[ResourcePermission("departments")]
public sealed class DepartmentsController(ManagementService<Department, DepartmentDto> service) : BaseController<DepartmentDto>(service);
