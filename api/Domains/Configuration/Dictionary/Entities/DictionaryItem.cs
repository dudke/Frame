// 页面路由 /configuration/dictionary
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Configuration.Entities;

/// <summary>
/// 组织字典条目 类型与编码联合唯一
/// </summary>
[SugarTable("sys_dictionary")]
[SugarIndex("ux_sys_dictionary_code", nameof(Type), OrderByType.Asc, nameof(Code), OrderByType.Asc, true)]
public sealed class DictionaryItem : BaseEntity
{
    /// <summary>
    /// 代码维护的系统字典 不允许删除
    /// </summary>
    [SugarColumn(ColumnDescription = "系统字典", DefaultValue = "false")] public bool IsSystem { get; set; }

    /// <summary>
    /// 字典类型
    /// </summary>
    [SugarColumn(ColumnDescription = "字典类型", Length = 100)] public string Type { get; set; } = "";
    /// <summary>
    /// 编码
    /// </summary>
    [SugarColumn(ColumnDescription = "编码", Length = 100)] public string Code { get; set; } = "";
    /// <summary>
    /// 名称
    /// </summary>
    [SugarColumn(ColumnDescription = "名称", Length = 100)] public string Name { get; set; } = "";
    /// <summary>
    /// 条目业务含义。
    /// </summary>
    [SugarColumn(Length = 1000, DefaultValue = "''")] public string Remark { get; set; } = "";
    /// <summary>
    /// 名称
    /// </summary>
    public int Sort { get; set; }
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")] public bool Enabled { get; set; } = true;
}
