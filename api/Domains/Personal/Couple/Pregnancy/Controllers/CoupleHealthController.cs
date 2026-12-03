using API.Domains.Personal.Couple.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Couple.Controllers;

/// <summary>日历和孕周摘要的有界读取，写入继续共用记录接口及校验。</summary>
[ApiController, Authorize, Route("api/personal/couple"), ResourcePermission("couple")]
public sealed class CoupleHealthController(CoupleService service) : ControllerBase
{
    /// <summary>共享空间最近十二次经期。</summary>
    [HttpGet("period-history"), ResourceAction("read")]
    public async Task<ApiResponse<object>> PeriodHistory([FromQuery] string owner = "mine") => ApiResponse<object>.Create(HttpContext, await service.PeriodHistory(owner));

    /// <summary>孕期档案及最多四十二周记录摘要。</summary>
    [HttpGet("pregnancy-overview"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Pregnancy([FromQuery] string owner = "mine") => ApiResponse<object>.Create(HttpContext, await service.PregnancyOverview(owner));
}
