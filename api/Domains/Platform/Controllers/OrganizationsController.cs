using API.Common.Controllers;
using API.Domains.Platform.Dtos;
using API.Domains.Platform.Services;
// 组织目录与独立数据库 HTTP 接口
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Platform.Controllers;
/// <summary>
/// 组织管理接口 继承统一 CRUD 导入导出
/// </summary>
/// <param name="service">模块业务服务</param>
[Route("api/organizations")]
[ResourcePermission("organizations")]
public sealed class OrganizationsController(OrganizationService service) : BaseController<OrganizationDto>(service)
{
    /// <summary>
    /// 删除组织接口，组织不能删除，请停用组织
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    /// <exception cref="BusinessException"></exception>
    [NonAction]
    public new Task<ApiResponse<object>> DeleteAsync(long id) => throw new BusinessException("组织不能删除，请停用组织", HttpStatusCode.MethodNotAllowed);
}
