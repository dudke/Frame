using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Personal.Entities;
[SugarTable("personal_accounting_migration")]
[SugarIndex("ux_accounting_migration_source", nameof(SourceDatabase), OrderByType.Asc, nameof(SourceTable), OrderByType.Asc, true)]
public sealed class AccountingMigration : BaseEntity
{
    [SugarColumn(Length = 63)] public string SourceDatabase { get; set; } = "";
    [SugarColumn(Length = 63)] public string SourceTable { get; set; } = "";
    public int SourceCount { get; set; }
    [SugarColumn(Length = 64)] public string SourceDigest { get; set; } = "";
    [SugarColumn(Length = 64, DefaultValue = "''")] public string TargetDigest { get; set; } = "";
    [SugarColumn(Length = 64, DefaultValue = "''")] public string FileManifestDigest { get; set; } = "";
    [SugarColumn(ColumnDataType = "text", DefaultValue = "'[]'")] public string TargetIdsJson { get; set; } = "[]";
    [SugarColumn(ColumnDataType = "text", DefaultValue = "'[]'")] public string SourceSnapshotJson { get; set; } = "[]";
    [SugarColumn(ColumnDataType = "text", DefaultValue = "'[]'")] public string TargetSnapshotJson { get; set; } = "[]";
    [SugarColumn(DefaultValue = "-1")] public int TargetCount { get; set; } = -1;
    [SugarColumn(Length = 16, DefaultValue = "'copy'")] public string Operation { get; set; } = "copy";
    [SugarColumn(Length = 16, DefaultValue = "'copied'")] public string State { get; set; } = "copied";
}
