using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Chat.Entities;
[SugarTable("personal_chat_request")]
[SugarIndex("ux_chat_request_pair", nameof(LowUserId), OrderByType.Asc, nameof(HighUserId), OrderByType.Asc, true)]
[SugarIndex("ix_chat_request_recipient", nameof(RecipientId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
[SugarIndex("ix_chat_request_sender", nameof(OwnerUserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class ChatContactRequest : AccountFeatureEntity
{
    public long LowUserId { get; set; }
    public long HighUserId { get; set; }
    public long RecipientId { get; set; }
    [SugarColumn(Length = 20)] public string Status { get; set; } = "pending";
}
[SugarTable("personal_chat_contact")]
[SugarIndex("ux_chat_contact_pair", nameof(LowUserId), OrderByType.Asc, nameof(HighUserId), OrderByType.Asc, true)]
[SugarIndex("ix_chat_contact_high", nameof(HighUserId), OrderByType.Asc)]
public sealed class ChatContact : AccountFeatureEntity
{
    public long LowUserId { get; set; }
    public long HighUserId { get; set; }
    public bool Active { get; set; } = true;
}
[SugarTable("personal_chat_block")]
[SugarIndex("ux_chat_block", nameof(OwnerUserId), OrderByType.Asc, nameof(TargetUserId), OrderByType.Asc, true)]
[SugarIndex("ix_chat_block_target", nameof(TargetUserId), OrderByType.Asc)]
public sealed class ChatBlock : AccountFeatureEntity
{
    public long TargetUserId { get; set; }
}
