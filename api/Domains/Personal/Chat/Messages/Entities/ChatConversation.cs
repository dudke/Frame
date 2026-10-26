using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Chat.Entities;
[SugarTable("personal_chat_conversation")]
[SugarIndex("ux_chat_conversation_pair", nameof(LowUserId), OrderByType.Asc, nameof(HighUserId), OrderByType.Asc, true)]
public sealed class ChatConversation : AccountFeatureEntity
{
    public long LowUserId { get; set; }
    public long HighUserId { get; set; }
    public long LastSequence { get; set; }
}
[SugarTable("personal_chat_member")]
[SugarIndex("ux_chat_member", nameof(OwnerUserId), OrderByType.Asc, nameof(ConversationId), OrderByType.Asc, true)]
[SugarIndex("ix_chat_member_conversation", nameof(ConversationId), OrderByType.Asc)]
public sealed class ChatMember : AccountFeatureEntity
{
    public long ConversationId { get; set; }
    public bool Pinned { get; set; }
    public bool Hidden { get; set; }
    public long ReadSequence { get; set; }
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? LastMessageAt { get; set; }
}
