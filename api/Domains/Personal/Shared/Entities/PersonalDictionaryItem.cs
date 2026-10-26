using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Personal.Entities;

/// <summary>个人分类与空间分类独立于组织字典；来源组织仅作审计。</summary>
[SugarTable("personal_dictionary")]
public sealed class PersonalDictionaryItem : BaseEntity
{
    [SugarColumn(Length = 16)] public string Scope { get; set; } = "account";
    public long OwnerId { get; set; }
    [SugarColumn(Length = 100)] public string Type { get; set; } = "";
    [SugarColumn(Length = 100)] public string Code { get; set; } = "";
    [SugarColumn(Length = 100)] public string Name { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public int Sort { get; set; }
    [SugarColumn(Length = 63)] public string SourceDatabase { get; set; } = "";
    public long? SourceItemId { get; set; }
}
