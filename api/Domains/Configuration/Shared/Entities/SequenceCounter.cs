using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Configuration.Entities;

/// <summary>
/// 组织内原子递增序列 不因缓存清除或应用重启回退
/// </summary>
[SugarTable("sys_sequence")]
[SugarIndex("ux_sys_sequence_code", nameof(Code), OrderByType.Asc, true)]
public sealed class SequenceCounter : BaseEntity
{
    /// <summary>
    /// 编码
    /// </summary>
    [SugarColumn(ColumnDescription = "编码", Length = 100)] public string Code { get; set; } = "";
    /// <summary>
    /// 编码
    /// </summary>
    public long Value { get; set; }
}
