using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Personal.Entities;

/// <summary>个人分类与空间分类独立于组织字典 来源组织仅作审计</summary>
[SugarTable("personal_dictionary")]
public sealed class PersonalDictionaryItem : BaseEntity
{
    /// <summary>作用域。</summary>
    [SugarColumn(Length = 16)] public string Scope { get; set; } = "account";
    /// <summary>所有者标识。</summary>
    public long OwnerId { get; set; }
    /// <summary>类型。</summary>
    [SugarColumn(Length = 100)] public string Type { get; set; } = "";
    /// <summary>业务编码。</summary>
    [SugarColumn(Length = 100)] public string Code { get; set; } = "";
    /// <summary>名称。</summary>
    [SugarColumn(Length = 100)] public string Name { get; set; } = "";
    /// <summary>是否启用。</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>排序值。</summary>
    public int Sort { get; set; }
    /// <summary>来源数据库。</summary>
    [SugarColumn(Length = 63)] public string SourceDatabase { get; set; } = "";
    /// <summary>来源字典项标识。</summary>
    public long? SourceItemId { get; set; }
}
