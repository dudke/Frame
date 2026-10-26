namespace API.Domains.Personal.Chat.Dtos;
public sealed record ChatContactInput(string ClientRequestId, long TargetUserId, int Version = 0);
public sealed record ChatHandleInput(string ClientRequestId, int Version, bool Accept);

// 标准查询列表只公开联系人展示字段，不开放账号内部字段。
public sealed class ChatContactRow
{
    public long Id {get;set;}
    [SqlSugar.SugarColumn(ColumnName="targetuserid")]
    public long TargetUserId {get;set;}
    public string Name {get;set;}="";
    [SqlSugar.SugarColumn(ColumnName="username")]
    public string UserName {get;set;}="";
    [SqlSugar.SugarColumn(ColumnName="avatardata")]
    public string? AvatarData {get;set;}
    public string Status {get;set;}="";
    public bool Incoming {get;set;}
    public bool Blocked {get;set;}
    public int Version {get;set;}
    [SqlSugar.SugarColumn(ColumnName="blockversion")]
    public int BlockVersion {get;set;}
    [SqlSugar.SugarColumn(ColumnName="createdat")]
    public DateTime CreatedAt {get;set;}
}
