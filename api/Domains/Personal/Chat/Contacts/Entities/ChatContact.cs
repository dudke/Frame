using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Chat.Entities;
/// <summary>聊天联系人申请</summary>
[SugarTable("personal_chat_request")]
[SugarIndex("ux_chat_request_pair", nameof(LowUserId), OrderByType.Asc, nameof(HighUserId), OrderByType.Asc, true)]
[SugarIndex("ix_chat_request_recipient", nameof(RecipientId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
[SugarIndex("ix_chat_request_sender", nameof(OwnerUserId), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class ChatContactRequest : AccountFeatureEntity
{
    /// <summary>双方中较小的用户标识。</summary>
    public long LowUserId { get; set; }
    /// <summary>双方中较大的用户标识。</summary>
    public long HighUserId { get; set; }
    /// <summary>申请接收者标识。</summary>
    public long RecipientId { get; set; }
    /// <summary>业务状态。</summary>
    [SugarColumn(Length = 20)] public string Status { get; set; } = "pending";
}
/// <summary>双方聊天联系人关系</summary>
[SugarTable("personal_chat_contact")]
[SugarIndex("ux_chat_contact_pair", nameof(LowUserId), OrderByType.Asc, nameof(HighUserId), OrderByType.Asc, true)]
[SugarIndex("ix_chat_contact_high", nameof(HighUserId), OrderByType.Asc)]
public sealed class ChatContact : AccountFeatureEntity
{
    /// <summary>较小用户为对方设置的私有备注，仅向本人投影。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(Length = 50, DefaultValue = "''")]
    public string LowRemark { get; set; } = "";
    /// <summary>较大用户为对方设置的私有备注，仅向本人投影。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(Length = 50, DefaultValue = "''")]
    public string HighRemark { get; set; } = "";
    /// <summary>双方中较小的用户标识。</summary>
    public long LowUserId { get; set; }
    /// <summary>双方中较大的用户标识。</summary>
    public long HighUserId { get; set; }
    /// <summary>是否有效。</summary>
    public bool Active { get; set; } = true;
}
/// <summary>用户聊天屏蔽关系</summary>
[SugarTable("personal_chat_block")]
[SugarIndex("ux_chat_block", nameof(OwnerUserId), OrderByType.Asc, nameof(TargetUserId), OrderByType.Asc, true)]
[SugarIndex("ix_chat_block_target", nameof(TargetUserId), OrderByType.Asc)]
public sealed class ChatBlock : AccountFeatureEntity
{
    /// <summary>目标用户标识。</summary>
    public long TargetUserId { get; set; }
}
