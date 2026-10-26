using API.Domains.Personal.Entities;
using SqlSugar;
namespace API.Domains.Personal.Chat.Entities;
[SugarTable("personal_chat_attachment")]
[SugarIndex("ux_chat_attachment_request",nameof(OwnerUserId),OrderByType.Asc,nameof(RequestId),OrderByType.Asc,true)]
public sealed class ChatAttachment : AccountFeatureEntity
{
    public long ConversationId {get;set;}
    [SugarColumn(IsNullable=true)] public long? MessageId {get;set;}
    [SugarColumn(Length=80)] public string RequestId {get;set;}="";
    [SugarColumn(Length=260)] public string FileName {get;set;}="";
    [System.Text.Json.Serialization.JsonIgnore, SugarColumn(Length=300)] public string StorageKey {get;set;}="";
    [SugarColumn(Length=100)] public string ContentType {get;set;}="application/octet-stream";
    public long Length {get;set;}
}
