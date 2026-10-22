// 页面路由 /configuration/system-config
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Configuration.Entities;

/// <summary>
/// 组织系统配置 不用于存储密码和密钥
/// </summary>
[SugarTable("sys_config")]
[SugarIndex("ux_sys_config_code", nameof(Code), OrderByType.Asc, true)]
public sealed class SystemConfig : BaseEntity
{
    /// <summary>
    /// 编码
    /// </summary>
    [SugarColumn(ColumnDescription = "编码", Length = 100)] public string Code { get; set; } = "";
    /// <summary>
    /// 名称
    /// </summary>
    [SugarColumn(ColumnDescription = "名称", Length = 100)] public string Name { get; set; } = "";
    /// <summary>
    /// 用途与生效位置说明。
    /// </summary>
    [SugarColumn(Length = 1000, DefaultValue = "''")] public string Remark { get; set; } = "";
    /// <summary>
    /// 配置值或当前序列值
    /// </summary>
    [SugarColumn(ColumnDescription = "配置值或当前序列值", ColumnDataType = "text")] public string Value { get; set; } = "";
}
