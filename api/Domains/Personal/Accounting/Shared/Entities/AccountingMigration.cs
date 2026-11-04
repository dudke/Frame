using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Personal.Entities;
/// <summary>记账迁移审计与恢复记录</summary>
[SugarTable("personal_accounting_migration")]
[SugarIndex("ux_accounting_migration_source", nameof(SourceDatabase), OrderByType.Asc, nameof(SourceTable), OrderByType.Asc, true)]
public sealed class AccountingMigration : BaseEntity
{
    /// <summary>来源数据库。</summary>
    [SugarColumn(Length = 63)] public string SourceDatabase { get; set; } = "";
    /// <summary>来源数据表。</summary>
    [SugarColumn(Length = 63)] public string SourceTable { get; set; } = "";
    /// <summary>来源记录数。</summary>
    public int SourceCount { get; set; }
    /// <summary>来源数据摘要。</summary>
    [SugarColumn(Length = 64)] public string SourceDigest { get; set; } = "";
    /// <summary>目标数据摘要。</summary>
    [SugarColumn(Length = 64, DefaultValue = "''")] public string TargetDigest { get; set; } = "";
    /// <summary>文件清单摘要。</summary>
    [SugarColumn(Length = 64, DefaultValue = "''")] public string FileManifestDigest { get; set; } = "";
    /// <summary>目标记录标识 JSON。</summary>
    [SugarColumn(ColumnDataType = "text", DefaultValue = "'[]'")] public string TargetIdsJson { get; set; } = "[]";
    /// <summary>来源数据快照 JSON。</summary>
    [SugarColumn(ColumnDataType = "text", DefaultValue = "'[]'")] public string SourceSnapshotJson { get; set; } = "[]";
    /// <summary>目标数据快照 JSON。</summary>
    [SugarColumn(ColumnDataType = "text", DefaultValue = "'[]'")] public string TargetSnapshotJson { get; set; } = "[]";
    /// <summary>目标记录数。</summary>
    [SugarColumn(DefaultValue = "-1")] public int TargetCount { get; set; } = -1;
    /// <summary>迁移操作类型。</summary>
    [SugarColumn(Length = 16, DefaultValue = "'copy'")] public string Operation { get; set; } = "copy";
    /// <summary>处理状态。</summary>
    [SugarColumn(Length = 16, DefaultValue = "'copied'")] public string State { get; set; } = "copied";
}
