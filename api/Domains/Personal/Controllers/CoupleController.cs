using API.Domains.Personal.Dtos;
using API.Domains.Personal.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Domains.Personal.Controllers;

/// <summary>
/// 情侣 JSON API 不接受个人空间代查对象参数
/// </summary>
/// <param name="service">业务服务</param>
[ApiController, Authorize, Route("api/couple"), ResourcePermission("couple")]
public sealed class CoupleController(CoupleService service) : ControllerBase
{
    /// <summary>
    /// 时光关联选项
    /// </summary>
    /// <param name="keyword">搜索</param>
    /// <param name="page">页码</param>
    /// <param name="visibility">目标分享范围</param>
    /// <param name="selectedId">已选标识</param>
    /// <returns>最小选项</returns>
    [HttpGet("references"), ResourceAction("read")]
    public async Task<ApiResponse<object>> References([FromQuery] string keyword = "", [FromQuery] int page = 1, [FromQuery] string visibility = "private", [FromQuery] string selectedId = "")
        => ApiResponse<object>.Create(HttpContext, await service.References(keyword, page, visibility, selectedId));
    /// <summary>
    /// 日历聚合 不复制生日和纪念日
    /// </summary>
    /// <param name="from">开始日期</param>
    /// <param name="until">结束日期</param>
    /// <returns>日历事件</returns>
    [HttpGet("calendar"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Calendar([FromQuery] string from, [FromQuery] string until) => ApiResponse<object>.Create(HttpContext, await service.Calendar(from, until));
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
    /// 从筛选后的候选中随机选择
    /// </summary>
    /// <param name="category">类型</param>
    /// <param name="minimum">最低预算</param>
    /// <param name="maximum">最高预算</param>
    /// <param name="location">地点</param>
    /// <param name="tag">标签</param>
    /// <param name="favorite">仅收藏</param>
    /// <returns>随机结果与数量</returns>
    [HttpGet("pick"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Pick([FromQuery] string category = "", [FromQuery] decimal minimum = 0, [FromQuery] decimal maximum = 999999999,
        [FromQuery] string location = "", [FromQuery] string tag = "", [FromQuery] bool favorite = false) => ApiResponse<object>.Create(HttpContext, await service.Pick(category, minimum, maximum, location, tag, favorite));
    /// <summary>
    /// 预设问题 不写入任何自动打卡记录
    /// </summary>
    /// <returns>问题</returns>
    [HttpGet("questions"), ResourceAction("read")]
    public ApiResponse<object> Questions() => ApiResponse<object>.Create(HttpContext, new[] { "最近哪件小事让你开心", "下次约会想做什么", "有什么事情希望我更了解你", "今年想一起完成什么", "你最喜欢我们的哪段回忆", "今天有什么需要我帮忙的" });
    /// <summary>
    /// 回顾候选及已保存回忆册预览
    /// </summary>
    /// <param name="from">开始</param>
    /// <param name="until">结束</param>
    /// <param name="albumId">回忆册</param>
    /// <returns>安全收录项目</returns>
    [HttpGet("memories"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Memories([FromQuery] string from, [FromQuery] string until, [FromQuery] long? albumId = null) => ApiResponse<object>.Create(HttpContext, await service.Memories(from, until, albumId));
    /// <summary>
    /// 打印前重新检查导出动作权限与来源记录授权
    /// </summary>
    /// <param name="from">开始</param>
    /// <param name="until">结束</param>
    /// <param name="albumId">回忆册</param>
    /// <returns>可打印数据</returns>
    [HttpGet("memories/print"), ResourceAction("export")]
    public async Task<ApiResponse<object>> PrintMemories([FromQuery] string from, [FromQuery] string until, [FromQuery] long? albumId = null) => ApiResponse<object>.Create(HttpContext, await service.Memories(from, until, albumId));
    /// <summary>
    /// 本人提醒中心
    /// </summary>
    /// <returns>提醒</returns>
    [HttpGet("reminders"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Reminders() => ApiResponse<object>.Create(HttpContext, await service.Reminders());
    /// <summary>
    /// 标记已读
    /// </summary>
    /// <param name="id">提醒</param>
    /// <returns>结果</returns>
    [HttpPost("reminders/{id:long}/read"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Read(long id) => ApiResponse<object>.Create(HttpContext, await service.ReadReminder(id));
    /// <summary>
    /// 读取关系与邀请
    /// </summary>
    /// <returns>首页</returns>
    [HttpGet, ResourceAction("read")]
    public async Task<ApiResponse<object>> Home() => ApiResponse<object>.Create(HttpContext, await service.Home());
    /// <summary>
    /// 邀请专用用户选项
    /// </summary>
    /// <param name="keyword">搜索</param>
    /// <returns>用户</returns>
    [HttpGet("users"), ResourceAction("invite")]
    public async Task<ApiResponse<object>> Users([FromQuery] string keyword = "") => ApiResponse<object>.Create(HttpContext, await service.Users(keyword));
    /// <summary>
    /// 创建定向邀请
    /// </summary>
    /// <param name="input">邀请</param>
    /// <returns>邀请凭据</returns>
    [HttpPost("invitations"), ResourceAction("invite")]
    public async Task<ApiResponse<object>> Invite(CoupleInviteInput input) => ApiResponse<object>.Create(HttpContext, await service.Invite(input));
    /// <summary>
    /// 受邀人明确接受
    /// </summary>
    /// <param name="id">邀请</param>
    /// <param name="input">来源与幂等标识</param>
    /// <returns>关系</returns>
    [HttpPost("invitations/{id:long}/accept"), ResourceAction("invite")]
    public async Task<ApiResponse<object>> Accept(long id, CoupleActionInput input) => ApiResponse<object>.Create(HttpContext, await service.Relationship(id, "accept", input));
    /// <summary>
    /// 拒绝或撤销邀请
    /// </summary>
    /// <param name="id">邀请</param>
    /// <returns>状态</returns>
    [HttpPost("invitations/{id:long}/revoke"), ResourceAction("invite")]
    public async Task<ApiResponse<object>> Revoke(long id) => ApiResponse<object>.Create(HttpContext, await service.Relationship(id, "revoke"));
    /// <summary>
    /// 任意一方解除绑定
    /// </summary>
    /// <param name="id">关系</param>
    /// <returns>状态</returns>
    [HttpPost("relationships/{id:long}/unbind"), ResourceAction("unbind")]
    public async Task<ApiResponse<object>> Unbind(long id) => ApiResponse<object>.Create(HttpContext, await service.Relationship(id, "unbind"));
    /// <summary>
    /// 更正在一起日期
    /// </summary>
    /// <param name="id">关系</param>
    /// <param name="input">日期</param>
    /// <returns>关系</returns>
    [HttpPut("relationships/{id:long}/date"), ResourceAction("update")]
    public async Task<ApiResponse<object>> Together(long id, CoupleInviteInput input) => ApiResponse<object>.Create(HttpContext, await service.Together(id, input));
    /// <summary>
    /// 分页读取安全内容
    /// </summary>
    /// <param name="kind">类型</param>
    /// <param name="page">页码</param>
    /// <param name="pageSize">条数</param>
    /// <param name="keyword">标题搜索</param>
    /// <param name="filters">公共查询条件</param>
    /// <param name="from">日期起点</param>
    /// <param name="until">日期终点</param>
    /// <param name="tag">标签</param>
    /// <returns>分页</returns>
    [HttpGet("records"), ResourceAction("read")]
    public async Task<ApiResponse<object>> List([FromQuery] string kind, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string keyword = "", [FromQuery] string? filters = null, [FromQuery] string from = "", [FromQuery] string until = "", [FromQuery] string tag = "")
        => ApiResponse<object>.Create(HttpContext, await service.List(kind, page, pageSize, keyword, filters, from, until, tag));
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
    /// 本人经期估计
    /// </summary>
    /// <returns>统计</returns>
    [HttpGet("period-statistics"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Statistics() => ApiResponse<object>.Create(HttpContext, await service.Statistics());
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
