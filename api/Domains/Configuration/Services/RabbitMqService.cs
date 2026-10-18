using API.Common.Services;
using API.Authentication.Services;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Repositories;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.DataProtection;
using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
namespace API.Domains.Configuration.Services;

/// <summary>
/// 消息队列配置输入 密码留空保留原值
/// </summary>
/// <param name="Host">服务器主机</param>
/// <param name="AmqpPort">消息端口</param>
/// <param name="ManagementPort">管理端口</param>
/// <param name="VirtualHost">虚拟主机</param>
/// <param name="UserName">认证用户名</param>
/// <param name="Password">待加密的密码 留空保留原值</param>
/// <param name="Https">管理接口是否使用 HTTPS</param>
/// <param name="Enabled">连接是否启用</param>
/// <param name="Name">配置显示名称</param>
/// <param name="Code">配置编码 空值表示新增</param>
/// <param name="UpdatedAt">读取时的并发版本</param>
public sealed record RabbitMqInput([Required, StringLength(200)] string Host, [Range(1,65535)] int AmqpPort,
    [Range(1,65535)] int ManagementPort, [Required, StringLength(200)] string VirtualHost,
    [Required, StringLength(100)] string UserName, [StringLength(1000)] string? Password,
    bool Https, bool Enabled, [Required, StringLength(100)] string Name, string? Code = null, DateTime? UpdatedAt = null);
/// <summary>
/// 消息诊断参数 队列名称在服务器附加组织范围
/// </summary>
/// <param name="Queue">诊断队列别名</param>
/// <param name="Message">消息内容</param>
/// <param name="Count">读取条数</param>
/// <param name="Consume">是否消费并删除消息 默认查看后重新入队</param>
public sealed record RabbitMqMessageInput([Required, RegularExpression("^[a-zA-Z0-9_-]{1,60}$")] string Queue,
    [StringLength(10000)] string Message = "", [Range(1,10)] int Count = 1, bool Consume = false);

/// <summary>
/// 通过管理接口执行组织隔离的消息队列连接及诊断
/// </summary>
/// <param name="repository">组织集成配置仓储</param>
/// <param name="organization">目标组织上下文</param>
/// <param name="protection">凭据加密服务</param>
/// <param name="clients">管理接口 HTTP 客户端</param>
/// <param name="current">当前操作账号</param>
public sealed class RabbitMqService(IntegrationAdminRepository repository, OrganizationContext organization,
    IDataProtectionProvider protection, IHttpClientFactory clients, CurrentUser current)
{
    /// <summary>
    /// 按业务隔离的凭据保护器 不返回解密后的凭据
    /// </summary>
    private IDataProtector Protector => protection.CreateProtector("Frame.RabbitMq.Password.v1");
    /// <summary>
    /// 返回隐藏凭据的连接列表
    /// </summary>
    /// <returns>配置列表</returns>
    public async Task<object> ListAsync() => (await repository.RabbitAccountsAsync()).Select(x => new {
        x.Code, x.Name, x.Host, x.AmqpPort, x.ManagementPort, x.VirtualHost, x.UserName, x.Https,
        x.Enabled, x.IsDefault, x.VerifiedAt, x.UpdatedAt, HasPassword = x.ProtectedPassword.Length > 0 });
    /// <summary>
    /// 保存连接并检查并发版本
    /// </summary>
    /// <param name="input">连接输入</param>
    /// <returns>保存后列表</returns>
    public async Task<object> SaveAsync(RabbitMqInput input)
    {
        if (Uri.CheckHostName(input.Host.Trim()) == UriHostNameType.Unknown) throw new BusinessException("RabbitMQ主机地址无效");
        var rows = await repository.RabbitAccountsAsync();
        var row = string.IsNullOrWhiteSpace(input.Code) ? new RabbitMqConnection { Code = Guid.NewGuid().ToString("N") }
            : rows.FirstOrDefault(x => x.Code == input.Code) ?? throw new BusinessException("RabbitMQ配置不存在");
        if (rows.Any(x => x.Id == row.Id) && row.UpdatedAt != input.UpdatedAt)
            throw new BusinessException("数据已被其他人修改，请刷新后重试", HttpStatusCode.Conflict);
        row.Name = input.Name.Trim(); row.Host = input.Host.Trim(); row.AmqpPort = input.AmqpPort;
        row.ManagementPort = input.ManagementPort; row.VirtualHost = input.VirtualHost; row.UserName = input.UserName;
        row.Https = input.Https; row.Enabled = input.Enabled; row.VerifiedAt = null;
        if (!string.IsNullOrEmpty(input.Password)) row.ProtectedPassword = Protector.Protect(input.Password);
        await repository.SaveAsync(row, current.Id);
        return new { row.Code, Accounts = await ListAsync() };
    }
    /// <summary>
    /// 验证管理认证与消息端口连通性
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>服务器版本与测试时间</returns>
    public async Task<object> TestAsync(string code, CancellationToken ct)
    {
        var row = await GetAsync(code);
        using var response = await CallAsync(row, HttpMethod.Get, "overview", null, ct);
        using var socket = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try { await socket.ConnectAsync(row.Host, row.AmqpPort, timeout.Token); }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException && !ct.IsCancellationRequested)
        { throw new BusinessException("RabbitMQ消息端口连接失败"); }
        row.VerifiedAt = DateTime.UtcNow;
        await repository.SaveAsync(row, current.Id);
        await repository.SelectRabbitAsync(code);
        return new { Version = response.RootElement.GetProperty("rabbitmq_version").GetString(), row.VerifiedAt };
    }
    /// <summary>
    /// 选择已通过测试的默认连接
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <returns>选择任务</returns>
    public async Task SelectAsync(string code)
    {
        var row = await GetAsync(code);
        if (!row.VerifiedAt.HasValue) throw new BusinessException("请先测试RabbitMQ连接");
        await repository.SelectRabbitAsync(code);
    }
    /// <summary>
    /// 发送持久化诊断消息至组织独立队列
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <param name="input">消息输入</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>路由结果</returns>
    public async Task<object> PublishAsync(string code, RabbitMqMessageInput input, CancellationToken ct)
    {
        var row = await GetAsync(code);
        var queue = QueueName(row, input.Queue); var exchange = $"frame.{organization.RequiredId}.{row.Code}.diagnostics";
        var vhost = Uri.EscapeDataString(row.VirtualHost);
        using var declared = await CallAsync(row, HttpMethod.Put, $"queues/{vhost}/{Uri.EscapeDataString(queue)}", new { durable = true, auto_delete = false, arguments = new { } }, ct);
        using var exchangeResult = await CallAsync(row, HttpMethod.Put, $"exchanges/{vhost}/{Uri.EscapeDataString(exchange)}", new { type = "direct", durable = true, auto_delete = false, @internal = false, arguments = new { } }, ct);
        using var binding = await CallAsync(row, HttpMethod.Post, $"bindings/{vhost}/e/{Uri.EscapeDataString(exchange)}/q/{Uri.EscapeDataString(queue)}", new { routing_key = queue, arguments = new { } }, ct);
        using var sent = await CallAsync(row, HttpMethod.Put, $"exchanges/{vhost}/{Uri.EscapeDataString(exchange)}/publish",
            new { properties = new { delivery_mode = 2 }, routing_key = queue, payload = input.Message, payload_encoding = "string" }, ct);
        if (!sent.RootElement.GetProperty("routed").GetBoolean()) throw new BusinessException("RabbitMQ消息未路由到队列");
        return new { Queue = queue, Routed = true };
    }
    /// <summary>
    /// 查看或显式消费诊断队列消息
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <param name="input">读取参数</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>消息内容</returns>
    public async Task<object> ReceiveAsync(string code, RabbitMqMessageInput input, CancellationToken ct)
    {
        var row = await GetAsync(code);
        using var result = await CallAsync(row, HttpMethod.Post,
            $"queues/{Uri.EscapeDataString(row.VirtualHost)}/{Uri.EscapeDataString(QueueName(row, input.Queue))}/get",
            new { count = input.Count, ackmode = input.Consume ? "ack_requeue_false" : "ack_requeue_true", encoding = "auto", truncate = 10000 }, ct);
        return result.RootElement.Clone();
    }
    /// <summary>
    /// 生成带组织与配置范围的诊断队列名称
    /// </summary>
    /// <param name="row">连接配置</param>
    /// <param name="alias">队列别名</param>
    /// <returns>完整队列名称</returns>
    private string QueueName(RabbitMqConnection row, string alias) => $"frame.{organization.RequiredId}.{row.Code}.{alias}";
    /// <summary>
    /// 读取当前组织的启用连接
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <returns>有效连接</returns>
    private async Task<RabbitMqConnection> GetAsync(string code) => (await repository.RabbitAccountsAsync())
        .FirstOrDefault(x => x.Code == code && x.Enabled) ?? throw new BusinessException("RabbitMQ配置不存在或未启用");
    /// <summary>
    /// 发送有超时且禁止重定向的管理请求 不返回服务端敏感错误
    /// </summary>
    /// <param name="row">连接配置</param>
    /// <param name="method">请求方法</param>
    /// <param name="path">相对接口路径</param>
    /// <param name="body">请求内容</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>管理响应</returns>
    private async Task<JsonDocument> CallAsync(RabbitMqConnection row, HttpMethod method, string path, object? body, CancellationToken ct)
    {
        var uri = new UriBuilder(row.Https ? "https" : "http", row.Host, row.ManagementPort, "api/" + path).Uri;
        using var message = new HttpRequestMessage(method, uri);
        string password;
        try { password = string.IsNullOrEmpty(row.ProtectedPassword) ? "" : Protector.Unprotect(row.ProtectedPassword); }
        catch (System.Security.Cryptography.CryptographicException) { throw new BusinessException("RabbitMQ密码无法解密，请重新保存密码"); }
        message.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(row.UserName + ":" + password)));
        if (body is not null) message.Content = JsonContent.Create(body);
        try
        {
            using var response = await clients.CreateClient("rabbitmq-management").SendAsync(message, ct);
            if (!response.IsSuccessStatusCode) throw new BusinessException("RabbitMQ管理接口请求失败，请检查连接、权限及队列");
            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonDocument.Parse(string.IsNullOrWhiteSpace(content) ? "{}" : content);
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        { throw new BusinessException("RabbitMQ连接失败，请检查管理端口和认证信息"); }
    }
}
