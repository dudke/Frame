using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Controllers;

/// <summary>个人字典 HTTP 接口</summary>
/// <param name="service">业务服务。</param>
[ApiController, Route("api/personal/dictionaries"), AuthenticatedOnly]
public sealed class PersonalDictionaryController(PersonalDictionaryService service) : ControllerBase
{
    /// <summary>个人字典：保存数据。</summary>
    /// <param name="type">类型。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    [HttpPut("{type}")]
    public async Task<ApiResponse<object>> Save(string type, PersonalDictionaryInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveAsync(type, input));
}
