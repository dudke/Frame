// 页面路由 /organization/departments
using API.Common.Controllers;
using API.Common.Services;
using API.Domains.OrganizationManagement.Dtos;
using API.Domains.OrganizationManagement.Entities;
using API.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.OrganizationManagement.Controllers;

/// <summary>
/// 组织内部部门管理 复用 CRUD 查询及导入导出
/// </summary>
/// <param name="service">部门业务</param>
[Route("api/departments")]
[ResourcePermission("departments")]
public sealed class DepartmentsController(ManagementService<Department, DepartmentDto> service) : BaseController<DepartmentDto>(service);
