using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Chat.Entities;
/// <summary>双人聊天会话</summary>
[SugarTable("personal_chat_conversation")]
[SugarIndex("ux_chat_conversation_pair", nameof(LowUserId), OrderByType.Asc, nameof(HighUserId), OrderByType.Asc, true)]
public sealed class ChatConversation : AccountFeatureEntity
{
    /// <summary>双方中较小的用户标识。</summary>
    public long LowUserId { get; set; }
    /// <summary>双方中较大的用户标识。</summary>
    public long HighUserId { get; set; }
    /// <summary>会话最新消息序号。</summary>
    public long LastSequence { get; set; }
}
/// <summary>用户的聊天会话偏好与已读状态</summary>
[SugarTable("personal_chat_member")]
[SugarIndex("ux_chat_member", nameof(OwnerUserId), OrderByType.Asc, nameof(ConversationId), OrderByType.Asc, true)]
[SugarIndex("ix_chat_member_conversation", nameof(ConversationId), OrderByType.Asc)]
public sealed class ChatMember : AccountFeatureEntity
{
    /// <summary>会话标识。</summary>
    public long ConversationId { get; set; }
    /// <summary>是否置顶会话。</summary>
    public bool Pinned { get; set; }
    /// <summary>是否隐藏会话。</summary>
    public bool Hidden { get; set; }
    /// <summary>本人清除历史的截止序号，不影响另一方记录。</summary>
    [SugarColumn(DefaultValue = "0")] public long ClearedSequence { get; set; }
    /// <summary>已读消息序号。</summary>
    public long ReadSequence { get; set; }
    /// <summary>最新消息时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? LastMessageAt { get; set; }
}
