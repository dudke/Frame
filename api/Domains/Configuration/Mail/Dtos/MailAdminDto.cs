// 页面路由 /configuration/mail
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Configuration.Dtos;

/// <summary>草稿列表只返回摘要，正文及附件由详情接口读取。</summary>
public sealed record MailDraftSummary(long Id, string To, string Subject, string Status, string Error, DateTime CreatedAt);

/// <summary>保存结果不重复回传刚提交的正文与附件。</summary>
public sealed record MailDraftSavedDto(long Id, DateTime? UpdatedAt);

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
