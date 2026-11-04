using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Chat.Entities;
/// <summary>聊天消息记录</summary>
[SugarTable("personal_chat_message")]
[SugarIndex("ux_chat_message_sequence", nameof(ConversationId), OrderByType.Asc, nameof(Sequence), OrderByType.Asc, true)]
[SugarIndex("ux_chat_message_request", nameof(OwnerUserId), OrderByType.Asc, nameof(ClientRequestId), OrderByType.Asc, true)]
[SugarIndex("ix_chat_message_sender_time", nameof(OwnerUserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class ChatMessage : AccountFeatureEntity
{
    /// <summary>附件存储键。</summary>
    [SugarColumn(IsIgnore=true)] public ChatAttachment? Attachment {get;set;}
    /// <summary>会话标识。</summary>
    public long ConversationId { get; set; }
    /// <summary>消息序号。</summary>
    public long Sequence { get; set; }
    /// <summary>客户端幂等请求标识。</summary>
    [SugarColumn(Length = 80)] public string ClientRequestId { get; set; } = "";
    /// <summary>消息正文。</summary>
    [SugarColumn(ColumnDataType = "text")] public string Body { get; set; } = "";
}
