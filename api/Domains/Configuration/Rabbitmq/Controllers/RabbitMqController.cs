// 页面路由 /configuration/rabbitmq
using API.Domains.Configuration.Dtos;
using API.Domains.Configuration.Services;
using API.Tools.Common;
using API.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Domains.Configuration.Controllers;

/// <summary>
/// 消息队列配置及诊断接口
/// </summary>
/// <param name="service">对应模块业务服务</param>
[ApiController, Authorize, Route("api/rabbitmq"), ResourcePermission("rabbitmq")]
public sealed class RabbitMqController(RabbitMqService service) : ControllerBase
{
    /// <summary>
    /// 查询隐藏凭据的消息队列配置
    /// </summary>
    /// <returns>配置列表响应</returns>
    [HttpGet, ResourceAction("read")]
    public async Task<ApiResponse<object>> List() => ApiResponse<object>.Create(HttpContext, await service.ListAsync());
    /// <summary>
    /// 保存组织消息队列配置
    /// </summary>
    /// <param name="input">连接配置</param>
    /// <returns>保存结果响应</returns>
    [HttpPut, ResourceAction("configure")]
    public async Task<ApiResponse<object>> Save(RabbitMqInput input) => ApiResponse<object>.Create(HttpContext, await service.SaveAsync(input));
    /// <summary>
    /// 测试管理认证及消息端口连通性
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>测试结果响应</returns>
    [HttpPost("{code}/test"), ResourceAction("test")]
    public async Task<ApiResponse<object>> Test(string code, CancellationToken ct) => ApiResponse<object>.Create(HttpContext, await service.TestAsync(code, ct));
    /// <summary>
    /// 选择下次使用的默认连接
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <returns>选择结果响应</returns>
    [HttpPost("{code}/select"), ResourceAction("configure")]
    public async Task<ApiResponse<object>> Select(string code) { await service.SelectAsync(code); return ApiResponse<object>.Create(HttpContext, await service.ListAsync()); }
    /// <summary>
    /// 发送组织诊断队列消息
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <param name="input">消息参数</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>发送结果响应</returns>
    [HttpPost("{code}/publish"), ResourceAction("publish")]
    public async Task<ApiResponse<object>> Publish(string code, RabbitMqMessageInput input, CancellationToken ct) => ApiResponse<object>.Create(HttpContext, await service.PublishAsync(code, input, ct));
    /// <summary>
    /// 查看或显式消费组织诊断消息
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <param name="input">读取参数</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>消息列表响应</returns>
    [HttpPost("{code}/receive"), ResourceAction("consume")]
    public async Task<ApiResponse<object>> Receive(string code, RabbitMqMessageInput input, CancellationToken ct) => ApiResponse<object>.Create(HttpContext, await service.ReceiveAsync(code, input, ct));
}
