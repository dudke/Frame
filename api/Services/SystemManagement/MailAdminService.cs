using API.Entities;
using API.Infrastructure;
using API.Repositories;
using API.Tools.Common;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.DataProtection;
using MimeKit;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json;
namespace API.Services;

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
public sealed record MailAccountInput([Required, StringLength(200)] string Host, [Range(1,65535)] int Port,
    [Required] string Security, [Required, EmailAddress, StringLength(200)] string From,
    [StringLength(200)] string UserName, [StringLength(1000)] string? Password, bool Enabled);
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
public sealed record MailDraftInput([Required(AllowEmptyStrings = true), StringLength(320)] string To,
    [Required(AllowEmptyStrings = true), StringLength(200)] string Subject, [Required(AllowEmptyStrings = true), StringLength(100000)] string Body, bool Html,
    MailAttachment[]? Attachments = null);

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
public sealed class MailAdminService(IntegrationAdminRepository repository, IDataProtectionProvider protection,
    IHttpContextAccessor http, ILogger<MailAdminService> logger, SystemInfrastructureService audit, IFileStorage storage, StorageKeys keys, FrameworkOptions limits)
{
    private IDataProtector Protector => protection.CreateProtector("Frame.MailAccount.Password.v1");
    private long? Actor => CurrentUser.ActorId(http.HttpContext);
    /// <summary>
    /// 读取组织邮件配置 只返回是否已保存密码
    /// </summary>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public async Task<object> ConfigAsync()
    {
        var row = await repository.FirstAsync<MailAccount>() ?? new MailAccount();
        return new { row.Host, row.Port, row.Security, row.From, row.UserName, row.Enabled, hasPassword = row.ProtectedPassword.Length > 0 };
    }
    /// <summary>
    /// 校验加密方式并保存配置 密码经数据保护服务加密
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SaveConfigAsync(MailAccountInput input)
    {
        if (input.Security is not ("StartTls" or "SslOnConnect" or "None")) throw new BusinessException("请选择有效的邮件加密方式");
        var row = await repository.FirstAsync<MailAccount>() ?? new MailAccount();
        row.Host = input.Host.Trim(); row.Port = input.Port; row.Security = input.Security;
        row.From = input.From; row.UserName = input.UserName; row.Enabled = input.Enabled;
        if (!string.IsNullOrEmpty(input.Password)) row.ProtectedPassword = Protector.Protect(input.Password);
        await repository.SaveAsync(row, Actor);
        await audit.AuditAsync("mail:configure", "default");
    }
    /// <summary>
    /// 使用已启用的数据库配置连接 SMTP 连接失败时释放客户端
    /// </summary>
    /// <param name="token">取消令牌</param>
    /// <param name="account">本次发送使用的配置快照 为空时读取当前组织配置</param>
    /// <returns>已连接并认证的 SMTP 客户端 由调用方释放</returns>
    private async Task<SmtpClient> ConnectAsync(CancellationToken token, MailAccount? account = null)
    {
        account ??= await repository.FirstAsync<MailAccount>();
        if (account is null || !account.Enabled) throw new BusinessException("请保存并启用当前组织的邮件配置", 409);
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
    public async Task TestAsync(CancellationToken token)
    {
        try { using var smtp = await ConnectAsync(token); await smtp.DisconnectAsync(true, token); }
        catch (BusinessException) { throw; }
        catch (Exception error) { logger.LogWarning(error, "邮件连接测试失败"); throw new BusinessException("邮件连接或认证失败，请检查主机、端口、加密方式和凭据", 400); }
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
    public async Task<MailMessageRecord> DraftAsync(long id) => await repository.GetAsync<MailMessageRecord>(id) ?? throw new BusinessException("邮件不存在", 404);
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
            if (total > limits.MaxUploadBytes) throw new BusinessException("附件总大小超过上传限制", 413);
            normalized.Add(new MailAttachment(attachment.Key, fileName, file.Length));
        }
        var row = id.HasValue ? await DraftAsync(id.Value) : new MailMessageRecord();
        if (row.Status is not ("Draft" or "Failed")) throw new BusinessException("已发送或正在发送的邮件不能编辑", 409);
        row.To = input.To; row.Subject = input.Subject; row.Body = input.Body; row.Html = input.Html; row.Status = "Draft"; row.Error = "";
        row.AttachmentsJson = JsonSerializer.Serialize(normalized, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (id.HasValue)
        {
            if (!await repository.UpdateDraftAsync(row, Actor)) throw new BusinessException("邮件状态已改变，请刷新列表", 409);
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
        if (row.Status is not ("Draft" or "Failed")) throw new BusinessException("仅允许删除草稿", 409);
        row.IsDeleted = true;
        if (!await repository.UpdateDraftAsync(row, Actor)) throw new BusinessException("邮件状态已改变，请刷新列表", 409);
    }
    /// <summary>
    /// 原子认领草稿后发送邮件 并记录成功或失败及耗时
    /// </summary>
    /// <param name="id">记录主键</param>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SendDraftAsync(long id, CancellationToken token)
    {
        var row = await DraftAsync(id);
        if (!MailboxAddress.TryParse(row.To, out _) || string.IsNullOrWhiteSpace(row.Subject) || string.IsNullOrWhiteSpace(row.Body))
            throw new BusinessException("发送前请填写有效的收件人、主题和正文");
        if (!await repository.ClaimMailAsync(id)) throw new BusinessException("邮件已经发送或正在发送，请刷新列表", 409);
        row = await DraftAsync(id);
        var watch = Stopwatch.StartNew();
        var log = new MailDeliveryLog { MessageId = id, To = row.To, Subject = row.Subject };
        try
        {
            if (!MailboxAddress.TryParse(row.To, out _) || string.IsNullOrWhiteSpace(row.Subject) || string.IsNullOrWhiteSpace(row.Body))
                throw new BusinessException("发送前请填写有效的收件人、主题和正文");
            var account = await repository.FirstAsync<MailAccount>() ?? throw new BusinessException("请先配置邮件");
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
            row.Status = "Failed"; row.Error = "发送失败，请检查邮件配置或网络后重试"; log.Result = row.Error;
        }
        finally
        {
            log.ElapsedMilliseconds = watch.ElapsedMilliseconds;
            // SMTP 无法参与数据库事务 仅将最终状态与历史记录原子保存
            await repository.SaveDeliveryAsync(row, log, Actor);
        }
        if (!log.IsSuccess) throw new BusinessException(row.Error, 502);
    }
    /// <summary>
    /// 先持久化草稿再发送 使后台任务发送的邮件同样可追踪
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SendImmediateAsync(MailDraftInput input, CancellationToken token)
    {
        var row = await SaveDraftAsync(null, input);
        await SendDraftAsync(row.Id, token);
    }
}
