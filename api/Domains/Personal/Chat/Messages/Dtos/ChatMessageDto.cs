namespace API.Domains.Personal.Chat.Dtos;
/// <summary>消息只传输显示 游标和重试匹配所需字段 不携带实体审计列</summary>
public sealed record ChatMessageView(long Id, long OwnerUserId, long ConversationId, long Sequence, string Body,
    string ClientRequestId, DateTime CreatedAt, ChatAttachmentView? Attachment, bool IsSystem)
{
    /// <summary>聊天消息：将实体转换为展示数据。</summary>
    /// <param name="row">数据记录。</param>
    /// <returns>操作结果。</returns>
    public static ChatMessageView From(API.Domains.Personal.Chat.Entities.ChatMessage row) => new(row.Id, row.OwnerUserId,
        row.ConversationId, row.Sequence, row.Body, row.ClientRequestId, API.Tools.Common.UtcTime.FromDatabase(row.CreatedAt),
        row.Attachment is null ? null : ChatAttachmentView.From(row.Attachment), row.ClientRequestId.StartsWith("system:friend:"));
}
/// <summary>附件公开元数据 下载仍经过会话成员授权</summary>
public sealed record ChatAttachmentView(long Id, long ConversationId, long? MessageId, string FileName, string ContentType, long Length)
{
    /// <summary>聊天附件：将实体转换为展示数据。</summary>
    /// <param name="row">数据记录。</param>
    /// <returns>操作结果。</returns>
    public static ChatAttachmentView From(API.Domains.Personal.Chat.Entities.ChatAttachment row)
        => new(row.Id, row.ConversationId, row.MessageId, row.FileName, row.ContentType, row.Length);
}
/// <summary>发送聊天消息的请求</summary>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
/// <param name="Body">消息正文。</param>
/// <param name="AttachmentId">附件标识。</param>
public sealed record ChatSendInput(string ClientRequestId, string Body, long? AttachmentId = null);
/// <summary>聊天消息已读请求</summary>
/// <param name="MessageId">消息标识。</param>
public sealed record ChatReadInput(long MessageId);
/// <summary>聊天会话偏好更新请求</summary>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
/// <param name="Version">并发版本号。</param>
/// <param name="Pinned">是否置顶会话。</param>
/// <param name="Hidden">是否隐藏会话。</param>
public sealed record ChatPreferenceInput(string ClientRequestId, int Version, bool Pinned, bool Hidden);
