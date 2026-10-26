using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Chat.Entities;
[SugarTable("personal_chat_message")]
[SugarIndex("ux_chat_message_sequence", nameof(ConversationId), OrderByType.Asc, nameof(Sequence), OrderByType.Asc, true)]
[SugarIndex("ux_chat_message_request", nameof(OwnerUserId), OrderByType.Asc, nameof(ClientRequestId), OrderByType.Asc, true)]
[SugarIndex("ix_chat_message_sender_time", nameof(OwnerUserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class ChatMessage : AccountFeatureEntity
{
    [SugarColumn(IsIgnore=true)] public ChatAttachment? Attachment {get;set;}
    public long ConversationId { get; set; }
    public long Sequence { get; set; }
    [SugarColumn(Length = 80)] public string ClientRequestId { get; set; } = "";
    [SugarColumn(ColumnDataType = "text")] public string Body { get; set; } = "";
}
