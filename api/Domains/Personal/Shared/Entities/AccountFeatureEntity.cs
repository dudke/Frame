using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Personal.Entities;

/// <summary>平台账号业务基类 组织不参与数据归属</summary>
public abstract class AccountFeatureEntity : BaseEntity
{
    /// <summary>所有者用户标识。</summary>
    public long OwnerUserId { get; set; }
    /// <summary>并发版本号。</summary>
    public int Version { get; set; } = 1;
}

/// <summary>个人功能幂等操作记录</summary>
[SugarTable("personal_command")]
[SugarIndex("ux_personal_command", nameof(OwnerUserId), OrderByType.Asc, nameof(RequestId), OrderByType.Asc, true)]
public sealed class PersonalCommand : AccountFeatureEntity
{
    /// <summary>幂等请求标识。</summary>
    [SugarColumn(Length = 80)] public string RequestId { get; set; } = "";
    /// <summary>操作类型。</summary>
    [SugarColumn(Length = 120)] public string Action { get; set; } = "";
    /// <summary>请求内容指纹。</summary>
    [SugarColumn(Length = 64)] public string Fingerprint { get; set; } = "";
    /// <summary>目标记录标识。</summary>
    public long TargetId { get; set; }
}
