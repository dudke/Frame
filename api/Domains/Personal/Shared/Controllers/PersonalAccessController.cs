using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Controllers;

[ApiController, Route("api/personal/access")]
public sealed class PersonalAccessController(PersonalAuthorizationService service) : ControllerBase
{
    [HttpGet("targets"), Permission("organizations:update")]
    public async Task<ApiResponse<object>> Targets([FromQuery] string name = "") => ApiResponse<object>.Create(HttpContext, await service.TargetsAsync(name));
    [HttpGet("{user:long}"), Permission("organizations:update")]
    public async Task<ApiResponse<object>> Get(long user) => ApiResponse<object>.Create(HttpContext, await service.GetAsync(user));
    [HttpPut("read"), Permission("organizations:update")]
    public async Task<ApiResponse<object>> SaveRead(PersonalAccessInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveReadAsync(input));
    [HttpPut("role"), Permission("organizations:update")]
    public async Task<ApiResponse<object>> SaveRole(PersonalRoleInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveRoleAsync(input));
}
