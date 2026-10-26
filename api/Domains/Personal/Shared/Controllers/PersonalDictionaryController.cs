using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Personal.Controllers;

[ApiController, Route("api/personal/dictionaries"), AuthenticatedOnly]
public sealed class PersonalDictionaryController(PersonalDictionaryService service) : ControllerBase
{
    [HttpPut("{type}")]
    public async Task<ApiResponse<object>> Save(string type, PersonalDictionaryInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveAsync(type, input));
}
