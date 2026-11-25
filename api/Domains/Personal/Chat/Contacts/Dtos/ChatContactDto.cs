namespace API.Domains.Personal.Chat.Dtos;
/// <summary>联系人操作请求</summary>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
/// <param name="TargetUserId">目标用户标识。</param>
/// <param name="Version">并发版本号。</param>
public sealed record ChatContactInput(string ClientRequestId, long TargetUserId, int Version = 0);
/// <summary>联系人申请处理请求</summary>
/// <param name="ClientRequestId">客户端幂等请求标识。</param>
/// <param name="Version">并发版本号。</param>
/// <param name="Accept">是否接受申请。</param>
public sealed record ChatHandleInput(string ClientRequestId, int Version, bool Accept);

/// <summary>修改本人联系人备注；空字符串表示清除备注。</summary>
public sealed record ChatRemarkInput(string ClientRequestId, int Version, string Remark);

// 标准查询列表只公开联系人展示字段 不开放账号内部字段
/// <summary>联系人列表展示数据</summary>
public sealed class ChatContactRow
{
    /// <summary>标识。</summary>
    public long Id {get;set;}
    /// <summary>目标用户标识。</summary>
    [SqlSugar.SugarColumn(ColumnName="targetuserid")]
    public long TargetUserId {get;set;}
    /// <summary>名称。</summary>
    public string Name {get;set;}="";
    /// <summary>当前账号为该联系人设置的备注。</summary>
    public string Remark {get;set;}="";
    /// <summary>用户账号。</summary>
    [SqlSugar.SugarColumn(ColumnName="username")]
    public string UserName {get;set;}="";
    /// <summary>头像数据。</summary>
    [SqlSugar.SugarColumn(ColumnName="avatardata")]
    public string? AvatarData {get;set;}
    /// <summary>业务状态。</summary>
    public string Status {get;set;}="";
    /// <summary>是否为收到的申请。</summary>
    public bool Incoming {get;set;}
    /// <summary>是否已屏蔽。</summary>
    public bool Blocked {get;set;}
    /// <summary>当前账号是否主动屏蔽了该联系人。</summary>
    [SqlSugar.SugarColumn(ColumnName="ownblocked")]
    public bool OwnBlocked {get;set;}
    /// <summary>并发版本号。</summary>
    public int Version {get;set;}
    /// <summary>屏蔽记录版本号。</summary>
    [SqlSugar.SugarColumn(ColumnName="blockversion")]
    public int BlockVersion {get;set;}
    /// <summary>创建时间。</summary>
    [SqlSugar.SugarColumn(ColumnName="createdat")]
    public DateTime CreatedAt {get;set;}
}

/// <summary>账号级待处理联系人提醒摘要，不携带头像和账号内部数据。</summary>
public sealed record PendingContactNotice(long Id,int Version,string Name,string UserName,DateTime CreatedAt);
/// <summary>待处理申请总数与有限数量的最新提醒。</summary>
public sealed record ContactNotificationsView(int Total,PendingContactNotice[] Items);
