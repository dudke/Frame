// 共用业务 /personal/couple 各页面的记录附件与互动
using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Couple.Controllers;

/// <summary>
/// 共享空间共用记录附件与互动接口 保留原有关系与动作授权
/// </summary>
/// <param name="service">共享空间业务服务</param>
[ApiController, Authorize, Route("api/personal/couple"), ResourcePermission("couple")]
public sealed class CoupleRecordsController(CoupleService service) : ControllerBase
{
    /// <summary>通知当前空间对象回答本人创建的问题。</summary>
    [HttpPost("records/{id:long}/notify"), ResourceAction("respond")]
    public async Task<ApiResponse<object>> Notify(long id, CoupleActionInput input) => ApiResponse<object>.Create(HttpContext, await service.NotifyQuestion(id, input));

    /// <summary>
    /// 获取安全评论 回应 答案和清单条目
    /// </summary>
    /// <param name="id">记录</param>
    /// <returns>互动</returns>
    [HttpGet("records/{id:long}/interactions"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Interactions(long id) => ApiResponse<object>.Create(HttpContext, await service.Interactions(id));
    /// <summary>
    /// 新建互动 负责人及接收方由关系边界限定
    /// </summary>
    /// <param name="id">父记录</param>
    /// <param name="kind">互动类型</param>
    /// <param name="input">内容与请求标识</param>
    /// <returns>保存结果</returns>
    [HttpPost("records/{id:long}/interactions/{kind}"), ResourceAction("respond")]
    public async Task<ApiResponse<object>> CreateInteraction(long id, string kind, CoupleInteractionInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveInteraction(id, kind, null, input));
    /// <summary>
    /// 基于修订编辑互动
    /// </summary>
    /// <param name="id">父记录</param>
    /// <param name="kind">类型</param>
    /// <param name="interactionId">互动</param>
    /// <param name="input">内容</param>
    /// <returns>保存结果</returns>
    [HttpPut("records/{id:long}/interactions/{kind}/{interactionId:long}"), ResourceAction("respond")]
    public async Task<ApiResponse<object>> UpdateInteraction(long id, string kind, long interactionId, CoupleInteractionInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveInteraction(id, kind, interactionId, input));
    /// <summary>
    /// 软删除互动
    /// </summary>
    /// <param name="id">父记录</param>
    /// <param name="interactionId">互动</param>
    /// <param name="revision">原修订</param>
    /// <returns>结果</returns>
    [HttpDelete("records/{id:long}/interactions/{interactionId:long}"), ResourceAction("respond")]
    public async Task<ApiResponse<object>> DeleteInteraction(long id, long interactionId, [FromQuery] int revision) => ApiResponse<object>.Create(HttpContext, await service.DeleteInteraction(id, interactionId, revision));
    /// <summary>
    /// 胶囊封存撤回及礼物手动揭晓
    /// </summary>
    /// <param name="id">记录</param>
    /// <param name="action">动作</param>
    /// <param name="revision">原修订</param>
    /// <returns>结果</returns>
    [HttpPost("records/{id:long}/lifecycle/{action}"), ResourceAction("update")]
    public async Task<ApiResponse<object>> Lifecycle(long id, string action, [FromQuery] int revision) => ApiResponse<object>.Create(HttpContext, await service.Lifecycle(id, action, revision));
    /// <summary>
    /// 分页读取安全内容
    /// </summary>
    /// <param name="kind">类型</param>
    /// <param name="page">页码</param>
    /// <param name="pageSize">条数</param>
    /// <param name="keyword">标题搜索</param>
    /// <param name="filters">公共查询条件</param>
    /// <returns>分页</returns>
    [HttpGet("records"), ResourceAction("read")]
    public async Task<ApiResponse<object>> List([FromQuery] string kind, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string keyword = "", [FromQuery] string? filters = null)
        => ApiResponse<object>.Create(HttpContext, await service.List(kind, page, pageSize, keyword, filters));
    /// <summary>
    /// 单条安全内容
    /// </summary>
    /// <param name="id">记录</param>
    /// <returns>详情</returns>
    [HttpGet("records/{id:long}"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Detail(long id) => ApiResponse<object>.Create(HttpContext, await service.Detail(id));
    /// <summary>
    /// 创建本人记录
    /// </summary>
    /// <param name="kind">类型</param>
    /// <param name="input">内容</param>
    /// <returns>记录</returns>
    [HttpPost("records/{kind}"), ResourceAction("create")]
    public async Task<ApiResponse<object>> Create(string kind, CoupleInput input) => ApiResponse<object>.Create(HttpContext, await service.Save(kind, null, input));
    /// <summary>
    /// 编辑本人记录及分享开关
    /// </summary>
    /// <param name="kind">类型</param>
    /// <param name="id">记录</param>
    /// <param name="input">内容与修订</param>
    /// <returns>记录</returns>
    [HttpPut("records/{kind}/{id:long}"), ResourceAction("update")]
    public async Task<ApiResponse<object>> Update(string kind, long id, CoupleInput input) => ApiResponse<object>.Create(HttpContext, await service.Save(kind, id, input));
    /// <summary>
    /// 软删除本人记录
    /// </summary>
    /// <param name="id">记录</param>
    /// <param name="revision">原修订</param>
    /// <returns>结果</returns>
    [HttpDelete("records/{id:long}"), ResourceAction("delete")]
    public async Task<ApiResponse<object>> Delete(long id, [FromQuery] int revision) => ApiResponse<object>.Create(HttpContext, await service.Delete(id, revision));
    /// <summary>
    /// 本人记录图片上传
    /// </summary>
    /// <param name="id">记录</param>
    /// <param name="file">图片</param>
    /// <param name="clientRequestId">幂等键</param>
    /// <param name="token">取消</param>
    /// <returns>图片标识</returns>
    [HttpPost("records/{id:long}/files"), ResourceAction("update")]
    public async Task<ApiResponse<object>> Upload(long id, IFormFile file, [FromForm] string clientRequestId, CancellationToken token)
        => ApiResponse<object>.Create(HttpContext, await service.Upload(id, file, clientRequestId, token));
    /// <summary>
    /// 按业务权限下载图片
    /// </summary>
    /// <param name="id">图片</param>
    /// <param name="token">取消</param>
    /// <returns>文件</returns>
    [HttpGet("files/{id:long}"), ResourceAction("read")]
    public async Task<IActionResult> Download(long id, CancellationToken token)
    {
        var file = await service.File(id, token); return File(file.Stream, Path.GetExtension(file.Name).Equals(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg", file.Name);
    }
    /// <summary>
    /// 软删除本人图片
    /// </summary>
    /// <param name="id">图片</param>
    /// <returns>结果</returns>
    [HttpDelete("files/{id:long}"), ResourceAction("update")]
    public async Task<ApiResponse<object>> DeleteFile(long id) => ApiResponse<object>.Create(HttpContext, await service.DeleteFile(id));
}
