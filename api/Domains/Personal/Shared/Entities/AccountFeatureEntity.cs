using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Personal.Entities;

/// <summary>平台账号业务基类；组织不参与数据归属。</summary>
public abstract class AccountFeatureEntity : BaseEntity
{
    public long OwnerUserId { get; set; }
    public int Version { get; set; } = 1;
}

[SugarTable("personal_command")]
[SugarIndex("ux_personal_command", nameof(OwnerUserId), OrderByType.Asc, nameof(RequestId), OrderByType.Asc, true)]
public sealed class PersonalCommand : AccountFeatureEntity
{
    [SugarColumn(Length = 80)] public string RequestId { get; set; } = "";
    [SugarColumn(Length = 120)] public string Action { get; set; } = "";
    [SugarColumn(Length = 64)] public string Fingerprint { get; set; } = "";
    public long TargetId { get; set; }
}
