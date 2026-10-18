using API.Authentication.Services;
using API.Common.Repositories;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Repositories;
using API.Domains.Logs.Entities;
using API.Infrastructure;
using API.Tools.Common;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.DataProtection;
using MimeKit;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json;
namespace API.Domains.Configuration.Services;

/// <summary>
/// 邮件服务器配置输入 空密码表示保留现有凭据
/// </summary>
/// <param name="Host">服务器主机地址</param>
/// <param name="Port">服务器端口</param>
/// <param name="Security">SMTP 加密连接方式</param>
/// <param name="From">发件人邮箱地址</param>
/// <param name="UserName">SMTP 登录账号</param>
/// <param name="Password">待加密保存的密码 留空保留已有凭据</param>
/// <param name="Enabled">是否启用</param>
/// <param name="Code">配置编码 空字符串表示新增</param>
/// <param name="Name">配置显示名称</param>
/// <param name="UpdatedAt">读取时的并发版本 更新时必须携带</param>
public sealed record MailAccountInput([Required, StringLength(200)] string Host, [Range(1,65535)] int Port,
    [Required] string Security, [Required, EmailAddress, StringLength(200)] string From,
    [Required(AllowEmptyStrings = true), StringLength(200)] string UserName, [StringLength(1000)] string? Password, bool Enabled,
    [StringLength(40)] string? Code = null, [StringLength(100)] string Name = "", DateTime? UpdatedAt = null);
/// <summary>
/// 附件存储引用 长度和所属组织在保存草稿时重新校验
/// </summary>
/// <param name="Key">业务键或组织文件键</param>
/// <param name="Name">名称</param>
/// <param name="Length">附件实际字节数</param>
public sealed record MailAttachment([Required] string Key, [Required, StringLength(200)] string Name, long Length);
/// <summary>
/// 草稿输入 允许保存未填完的内容 发送前再次校验
/// </summary>
/// <param name="To">收件人地址</param>
/// <param name="Subject">邮件主题</param>
/// <param name="Body">邮件正文</param>
/// <param name="Html">是否发送 HTML 正文</param>
/// <param name="Attachments">已上传附件的组织文件引用集合</param>
/// <param name="AccountCode">发送配置编码 为空时使用组织默认项</param>
/// <param name="UpdatedAt">读取时的并发版本 更新时必须携带</param>
public sealed record MailDraftInput([Required(AllowEmptyStrings = true), StringLength(320)] string To,
    [Required(AllowEmptyStrings = true), StringLength(200)] string Subject, [Required(AllowEmptyStrings = true), StringLength(100000)] string Body, bool Html,
    MailAttachment[]? Attachments = null, [StringLength(40)] string AccountCode = "", DateTime? UpdatedAt = null);

/// <summary>
/// 邮件维护业务 配置 草稿与发送记录按组织持久化
/// </summary>
/// <param name="repository">组织数据访问仓储</param>
/// <param name="protection">凭据数据保护服务</param>
/// <param name="http">当前 HTTP 请求访问器</param>
/// <param name="logger">结构化日志记录器</param>
/// <param name="audit">业务操作审计服务</param>
/// <param name="storage">组织文件存储服务</param>
/// <param name="keys">组织文件键生成与校验服务</param>
/// <param name="limits">框架容量及查询限制</param>
/// <param name="unit">组织配置保存事务边界</param>
/// <param name="organization">当前组织上下文</param>
public sealed class MailAdminService(IntegrationAdminRepository repository, IDataProtectionProvider protection,
    IHttpContextAccessor http, ILogger<MailAdminService> logger, SystemInfrastructureService audit, IFileStorage storage, StorageKeys keys, FrameworkOptions limits, DatabaseUnitOfWork unit,
    API.Common.Services.OrganizationContext organization)
{
    /// <summary>
    /// 按业务隔离的凭据保护器 不返回解密后的凭据
    /// </summary>
    private IDataProtector Protector => protection.CreateProtector("Frame.MailAccount.Password.v1");
    /// <summary>
    /// 从当前已验证请求取得操作账号标识
    /// </summary>
    private long? Actor => CurrentUser.ActorId(http.HttpContext);
    /// <summary>
    /// 读取组织邮件配置 只返回是否已保存密码
    /// </summary>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    /// <param name="code">连接配置编码</param>
    public async Task<object> ConfigAsync(string? code = null)
    {
        var saved = await FindAccountAsync(code);
        var row = saved ?? new MailAccount();
        return new { configured = saved is not null, Code = saved?.Code ?? "", row.Name, row.Host, row.Port, row.Security, row.From, row.UserName, row.Enabled,
            row.IsDefault, row.VerifiedAt, row.UpdatedAt, hasPassword = row.ProtectedPassword.Length > 0 };
    }
    /// <summary>
    /// 列出当前组织测试通过的配置 不返回凭据
    /// </summary>
    /// <returns>可选配置列表</returns>
    public async Task<object> AccountsAsync() => (await repository.MailAccountsAsync()).Where(x => x.VerifiedAt.HasValue)
        .Select(x => new { x.Code, x.Name, x.Host, x.Port, x.Security, x.From, x.UserName, x.Enabled, x.IsDefault, x.VerifiedAt }).ToArray();
    /// <summary>
    /// 按编码查找组织配置 未指定时读取上次选择
    /// </summary>
    /// <param name="code">配置编码</param>
    /// <returns>组织配置或空</returns>
    private async Task<MailAccount?> FindAccountAsync(string? code)
    {
        var rows = await repository.MailAccountsAsync();
        return string.IsNullOrEmpty(code) ? rows.FirstOrDefault(x => x.IsDefault) ?? rows.FirstOrDefault(x => x.Code == "default") ?? rows.FirstOrDefault()
            : rows.FirstOrDefault(x => x.Code == code);
    }
    /// <summary>
    /// 保存当前组织默认邮件连接
    /// </summary>
    /// <param name="code">已验证配置编码</param>
    /// <returns>保存完成任务</returns>
    public async Task SelectAsync(string code)
    {
        await unit.ExecuteAsync(async () => { await repository.SelectMailAccountAsync(code); return true; }, "mail-config:" + organization.RequiredId);
    }
    /// <summary>
    /// 校验加密方式并保存配置 密码经数据保护服务加密
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>异步操作完成任务</returns>
    public Task<string> SaveConfigAsync(MailAccountInput input) => unit.ExecuteAsync(async () =>
    {
        if (input.Security is not ("StartTls" or "SslOnConnect" or "None")) throw new BusinessException("请选择有效的邮件加密方式");
        var host = input.Host.Trim();
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown) throw new BusinessException("SMTP主机请填写域名或IP地址 不要填写网址");
        var row = input.Code == "" ? new MailAccount { Code = Guid.NewGuid().ToString("N") } : await FindAccountAsync(input.Code)
            ?? (input.Code is null ? new MailAccount() : throw new BusinessException("邮件不存在", HttpStatusCode.NotFound));
        var userName = input.UserName.Trim();
        if (row.UpdatedAt != input.UpdatedAt) throw new BusinessException("数据已被其他人修改，请刷新后重试", HttpStatusCode.Conflict);
        if (input.Enabled && userName.Length > 0 && string.IsNullOrEmpty(input.Password)
            && (row.ProtectedPassword.Length == 0 || row.UserName != userName))
            throw new BusinessException("启用邮件认证时请填写当前账号的密码或邮箱授权码");
        if (row.Host != host || row.Port != input.Port || row.Security != input.Security || row.From != input.From.Trim()
            || row.UserName != userName || !string.IsNullOrEmpty(input.Password)) row.VerifiedAt = null;
        row.Name = string.IsNullOrWhiteSpace(input.Name) ? input.From.Trim() : input.Name.Trim();
        row.Host = host; row.Port = input.Port; row.Security = input.Security;
        row.From = input.From.Trim(); row.UserName = userName; row.Enabled = input.Enabled;
        if (!string.IsNullOrEmpty(input.Password)) row.ProtectedPassword = Protector.Protect(input.Password);
        await repository.SaveAsync(row, Actor);
        await audit.AuditAsync("mail:configure", row.Code);
        return row.Code;
    }, "mail-config:" + organization.RequiredId);

    /// <summary>
    /// 使用已启用的数据库配置连接 SMTP 连接失败时释放客户端
    /// </summary>
    /// <param name="token">取消令牌</param>
    /// <param name="account">本次发送使用的配置快照 为空时读取当前组织配置</param>
    /// <returns>已连接并认证的 SMTP 客户端 由调用方释放</returns>
    private async Task<SmtpClient> ConnectAsync(CancellationToken token, MailAccount? account = null)
    {
        account ??= await FindAccountAsync(null);
        if (account is null || !account.Enabled) throw new BusinessException("请保存并启用当前组织的邮件配置", HttpStatusCode.Conflict);
        var client = new SmtpClient { Timeout = 15000 };
        try
        {
            await client.ConnectAsync(account.Host, account.Port, Enum.Parse<SecureSocketOptions>(account.Security), token);
            if (!string.IsNullOrWhiteSpace(account.UserName))
                await client.AuthenticateAsync(account.UserName, account.ProtectedPassword.Length == 0 ? "" : Protector.Unprotect(account.ProtectedPassword), token);
            return client;
        }
        catch { client.Dispose(); throw; }
    }
    /// <summary>
    /// 验证已保存配置的 SMTP 连接与认证 不发送邮件
    /// </summary>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    /// <param name="code">连接配置编码</param>
    public async Task TestAsync(CancellationToken token, string? code = null)
    {
        var account = await FindAccountAsync(code) ?? throw new BusinessException("请先配置邮件");
        try { using var smtp = await ConnectAsync(token, account); await smtp.DisconnectAsync(true, token); }
        catch (BusinessException) { throw; }
        catch (Exception error) { logger.LogWarning(error, "邮件连接测试失败"); throw new BusinessException(FailureMessage(error), HttpStatusCode.BadRequest); }
        await unit.ExecuteAsync(async () =>
        {
            var latest = await FindAccountAsync(account.Code) ?? throw new BusinessException("请先配置邮件");
            if (latest.Host != account.Host || latest.Port != account.Port || latest.Security != account.Security || latest.From != account.From
                || latest.UserName != account.UserName || latest.ProtectedPassword != account.ProtectedPassword || !latest.Enabled)
                throw new BusinessException("邮件状态已改变，请刷新列表", HttpStatusCode.Conflict);
            latest.VerifiedAt = DateTime.UtcNow;
            await repository.SaveAsync(latest, Actor);
            if (!(await repository.MailAccountsAsync()).Any(x => x.IsDefault && x.Enabled && x.VerifiedAt.HasValue))
                await repository.SelectMailAccountAsync(latest.Code);
            return true;
        }, "mail-config:" + organization.RequiredId);
    }
    /// <summary>
    /// 在草稿和失败邮件范围内应用统一字段查询
    /// </summary>
    /// <param name="page">页码 从一开始</param>
    /// <param name="size">每页记录数</param>
    /// <param name="search">兼容的关键词筛选</param>
    /// <param name="filters">统一字段查询条件 JSON</param>
    /// <returns>当前页记录 总数及分页信息</returns>
    public Task<PageResponse<MailMessageRecord>> DraftsAsync(int page, int size, string? search, string? filters = null)
        => repository.PageAsync<MailMessageRecord>(page, size, x => (x.Status == "Draft" || x.Status == "Failed")
            && (search == null || search == "" || x.Subject.Contains(search) || x.To.Contains(search)), filters);
    /// <summary>
    /// 查询每次发送记录 固定条件与字段查询共同生效
    /// </summary>
    /// <param name="page">页码 从一开始</param>
    /// <param name="size">每页记录数</param>
    /// <param name="search">兼容的关键词筛选</param>
    /// <param name="success">发送结果筛选 为空时不限制</param>
    /// <param name="filters">统一字段查询条件 JSON</param>
    /// <returns>当前页记录 总数及分页信息</returns>
    public Task<PageResponse<MailDeliveryLog>> HistoryAsync(int page, int size, string? search, bool? success, string? filters = null)
    {
        var hasResult = success.HasValue;
        var result = success.GetValueOrDefault();
        var keyword = search ?? "";
        return repository.PageAsync<MailDeliveryLog>(page, size, x => (keyword == "" || x.Subject.Contains(keyword) || x.To.Contains(keyword))
            && (!hasResult || x.IsSuccess == result), filters);
    }
    /// <summary>
    /// 读取当前组织的邮件内容 找不到时返回业务错误
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<MailMessageRecord> DraftAsync(long id) => await repository.GetAsync<MailMessageRecord>(id) ?? throw new BusinessException("邮件不存在", HttpStatusCode.NotFound);
    /// <summary>
    /// 校验附件归属和实际大小后保存草稿 避免覆盖发送中的邮件
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<MailMessageRecord> SaveDraftAsync(long? id, MailDraftInput input)
    {
        var attachments = input.Attachments ?? [];
        if (attachments.Length > 10) throw new BusinessException("最多选择10个附件");
        long total = 0;
        var normalized = new List<MailAttachment>();
        foreach (var attachment in attachments)
        {
            if (attachment is null) throw new BusinessException("附件信息不能为空");
            keys.Validate(attachment.Key);
            if (string.IsNullOrWhiteSpace(attachment.Name) || attachment.Name.Length > 200) throw new BusinessException("附件名称无效");
            var fileName = Path.GetFileName(attachment.Name);
            if (string.IsNullOrWhiteSpace(fileName)) throw new BusinessException("附件名称无效");
            await using var file = await storage.OpenReadAsync(attachment.Key);
            // 附件大小与名称以服务端验证结果为准 不信任客户端提交的长度
            total = checked(total + file.Length);
            if (total > limits.MaxUploadBytes) throw new BusinessException("附件总大小超过上传限制", HttpStatusCode.RequestEntityTooLarge);
            normalized.Add(new MailAttachment(attachment.Key, fileName, file.Length));
        }
        var row = id.HasValue ? await DraftAsync(id.Value) : new MailMessageRecord();
        if (id.HasValue && row.UpdatedAt != input.UpdatedAt) throw new BusinessException("数据已被其他人修改，请刷新后重试", HttpStatusCode.Conflict);
        if (row.Status is not ("Draft" or "Failed")) throw new BusinessException("已发送或正在发送的邮件不能编辑", HttpStatusCode.Conflict);
        row.To = input.To; row.Subject = input.Subject; row.Body = input.Body; row.Html = input.Html; row.Status = "Draft"; row.Error = "";
        row.AttachmentsJson = JsonSerializer.Serialize(normalized, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (!string.IsNullOrEmpty(input.AccountCode))
        {
            var selected = await FindAccountAsync(input.AccountCode);
            if (selected is not { Enabled: true, VerifiedAt: not null }) throw new BusinessException("请先保存并测试邮件配置");
        }
        row.AccountCode = input.AccountCode;
        if (id.HasValue)
        {
            if (!await repository.UpdateDraftAsync(row, Actor)) throw new BusinessException("邮件状态已改变，请刷新列表", HttpStatusCode.Conflict);
        }
        else await repository.SaveAsync(row, Actor);
        return row;
    }
    /// <summary>
    /// 仅软删除可编辑草稿 保留发送历史
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <returns>异步操作完成任务</returns>
    public async Task DeleteDraftAsync(long id)
    {
        var row = await DraftAsync(id);
        if (row.Status is not ("Draft" or "Failed")) throw new BusinessException("仅允许删除草稿", HttpStatusCode.Conflict);
        row.IsDeleted = true;
        if (!await repository.UpdateDraftAsync(row, Actor)) throw new BusinessException("邮件状态已改变，请刷新列表", HttpStatusCode.Conflict);
    }
    /// <summary>
    /// 原子认领草稿后发送邮件 并记录成功或失败及耗时
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    /// <param name="accountCode">发送账户配置编码</param>
    public async Task SendDraftAsync(long id, CancellationToken token, string? accountCode = null)
    {
        var row = await DraftAsync(id);
        if (!MailboxAddress.TryParse(row.To, out _) || string.IsNullOrWhiteSpace(row.Subject) || string.IsNullOrWhiteSpace(row.Body))
            throw new BusinessException("发送前请填写有效的收件人、主题和正文");
        var account = await FindAccountAsync(accountCode ?? (row.AccountCode.Length > 0 ? row.AccountCode : null));
        if (account is not { Enabled: true, VerifiedAt: not null }) throw new BusinessException("请先保存并测试邮件配置", HttpStatusCode.Conflict);
        if (!await repository.ClaimMailAsync(id)) throw new BusinessException("邮件已经发送或正在发送，请刷新列表", HttpStatusCode.Conflict);
        row = await DraftAsync(id);
        row.AccountCode = account.Code;
        var watch = Stopwatch.StartNew();
        var log = new MailDeliveryLog { MessageId = id, To = row.To, Subject = row.Subject, AccountCode = account.Code };
        try
        {
            if (!MailboxAddress.TryParse(row.To, out _) || string.IsNullOrWhiteSpace(row.Subject) || string.IsNullOrWhiteSpace(row.Body))
                throw new BusinessException("发送前请填写有效的收件人、主题和正文");
            using var smtp = await ConnectAsync(token, account);
            using var message = new MimeMessage { Subject = row.Subject };
            var body = new Multipart("mixed") { new TextPart(row.Html ? "html" : "plain") { Text = row.Body } };
            message.Body = body;
            foreach (var attachment in JsonSerializer.Deserialize<MailAttachment[]>(row.AttachmentsJson, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [])
            {
                var file = await storage.OpenReadAsync(attachment.Key, token);
                body.Add(new MimePart("application", "octet-stream") { Content = new MimeContent(file),
                    ContentDisposition = new ContentDisposition(ContentDisposition.Attachment), ContentTransferEncoding = ContentEncoding.Base64,
                    FileName = Path.GetFileName(attachment.Name) });
            }
            // 同一草稿重试沿用 Message Id 便于收件方识别重复投递
            message.MessageId = $"frame-{id}@{MailboxAddress.Parse(account.From).Address.Split('@').Last()}";
            message.From.Add(MailboxAddress.Parse(account.From)); message.To.Add(MailboxAddress.Parse(row.To));
            await smtp.SendAsync(message, token);
            row.Status = "Sent"; row.SentAt = DateTime.UtcNow; row.Error = "";
            log.IsSuccess = true; log.Result = "SMTP 已接受";
            // 发送成功后断开失败不应把邮件重新标记为可重发
            try { await smtp.DisconnectAsync(true, token); } catch (Exception error) { logger.LogWarning(error, "邮件发送成功，断开SMTP连接失败"); }
        }
        catch (Exception error)
        {
            logger.LogError(error, "邮件发送失败 MessageId={MessageId}", id);
            row.Status = "Failed"; row.Error = FailureMessage(error); log.Result = row.Error;
        }
        finally
        {
            log.ElapsedMilliseconds = watch.ElapsedMilliseconds;
            // SMTP 无法参与数据库事务 仅将最终状态与历史记录原子保存
            await repository.SaveDeliveryAsync(row, log, Actor);
        }
        if (!log.IsSuccess) throw new BusinessException(row.Error, HttpStatusCode.BadGateway);
        // 邮件已被 SMTP 接受 后续默认配置选择失败不能把成功发送报告成失败
        try { await SelectAsync(account.Code); }
        catch (Exception error) { logger.LogWarning(error, "邮件已发送 默认配置同步失败 AccountCode={AccountCode}", account.Code); }
    }
    /// <summary>
    /// 将发送异常映射为可操作提示 不向页面公开服务器原文或凭据
    /// </summary>
    /// <param name="error">连接或投递异常</param>
    /// <returns>可本地化的失败说明</returns>
    private static string FailureMessage(Exception error) => error switch
    {
        BusinessException business when business.Parameters.Count == 0 => business.MessageTemplate,
        SslHandshakeException => "SMTP证书或加密握手失败 请核对端口和加密方式",
        MailKit.Security.AuthenticationException => "SMTP认证失败 请检查账号并使用邮箱授权码或应用专用密码",
        System.Security.Cryptography.CryptographicException => "已保存的邮件凭据无法解密 请重新填写密码并保存配置",
        System.Net.Sockets.SocketException => "无法连接SMTP服务器 请检查主机端口和网络",
        SmtpCommandException => "SMTP服务器拒绝邮件 请检查发件人收件人及邮箱发送限制",
        TimeoutException or OperationCanceledException => "邮件操作超时 请检查网络并确认发送历史后再重试",
        IOException => "邮件连接中断 请检查网络并确认发送历史后再重试",
        _ => "邮件发送失败 请检查邮件配置并查看日志"
    };
    /// <summary>
    /// 先持久化草稿再发送 使后台任务发送的邮件同样可追踪
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SendImmediateAsync(MailDraftInput input, CancellationToken token)
    {
        await SendComposedAsync(input, token);
    }
    /// <summary>
    /// 已授权业务动作内部完成保存和附件校验 不额外要求技术权限
    /// </summary>
    /// <param name="input">邮件正文及附件</param>
    /// <param name="token">取消令牌</param>
    /// <param name="id">可选草稿主键</param>
    /// <returns>已发送邮件主键</returns>
    public async Task<long> SendComposedAsync(MailDraftInput input, CancellationToken token, long? id = null)
    {
        var row = await SaveDraftAsync(id, input);
        await SendDraftAsync(row.Id, token);
        return row.Id;
    }
}
