using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Chat.Entities;
/// <summary>聊天附件记录</summary>
[SugarTable("personal_chat_attachment")]
[SugarIndex("ux_chat_attachment_request",nameof(OwnerUserId),OrderByType.Asc,nameof(RequestId),OrderByType.Asc,true)]
public sealed class ChatAttachment : AccountFeatureEntity
{
    /// <summary>会话标识。</summary>
    public long ConversationId {get;set;}
    /// <summary>消息标识。</summary>
    [SugarColumn(IsNullable=true)] public long? MessageId {get;set;}
    /// <summary>幂等请求标识。</summary>
    [SugarColumn(Length=80)] public string RequestId {get;set;}="";
    /// <summary>文件名称。</summary>
    [SugarColumn(Length=260)] public string FileName {get;set;}="";
    /// <summary>文件存储键。</summary>
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(Length=300)] public string StorageKey {get;set;}="";
    /// <summary>文件媒体类型。</summary>
    [SugarColumn(Length=100)] public string ContentType {get;set;}="application/octet-stream";
    /// <summary>文件字节数。</summary>
    public long Length {get;set;}
}
