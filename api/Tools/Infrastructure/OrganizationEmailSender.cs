using API.Services;
namespace API.Infrastructure;
/// <summary>
/// 所有邮件入口使用组织数据库配置 并保留草稿与发送历史
/// </summary>
/// <param name="service">对应模块的业务服务</param>
public sealed class OrganizationEmailSender(MailAdminService service) : IEmailSender
{
    /// <summary>
    /// 先保存草稿再发送 使用当前组织的数据库邮件配置
    /// </summary>
    /// <param name="to">收件人地址</param>
    /// <param name="subject">邮件主题</param>
    /// <param name="body">邮件正文</param>
    /// <param name="html">是否发送 HTML 正文</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public Task SendAsync(string to, string subject, string body, bool html = false, CancellationToken cancellationToken = default)
        => service.SendImmediateAsync(new MailDraftInput(to, subject, body, html), cancellationToken);
}
