// 页面路由 /platform/code-generator
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Platform.Entities;

/// <summary>
/// 当前组织的代码预览与生成历史 保存操作时的结构和源码快照
/// </summary>
[SugarTable("sys_code_generation_history", TableDescription = "代码生成历史")]
public sealed class CodeGenerationHistory : BaseEntity
{
    /// <summary>
    /// 主表名称
    /// </summary>
    [SugarColumn(ColumnDescription = "主表名称", Length = 50)]
    public string TableName { get; set; } = "";
    /// <summary>
    /// 模块中文名称
    /// </summary>
    [SugarColumn(ColumnDescription = "模块中文名称", Length = 100)]
    public string Description { get; set; } = "";
    /// <summary>
    /// 操作类型 预览或生成
    /// </summary>
    [SugarColumn(ColumnDescription = "操作类型", Length = 20)]
    public string Action { get; set; } = "";
    /// <summary>
    /// 执行状态 进行中成功或失败
    /// </summary>
    [SugarColumn(ColumnDescription = "执行状态", Length = 20)]
    public string Status { get; set; } = "running";
    /// <summary>
    /// 是否生成菜单
    /// </summary>
    [SugarColumn(ColumnDescription = "是否生成菜单")]
    public bool CreateMenu { get; set; }
    /// <summary>
    /// 手工表结构快照
    /// </summary>
    [SugarColumn(ColumnDescription = "表结构快照", ColumnDataType = "text")]
    public string InputJson { get; set; } = "";
    /// <summary>
    /// 前后端源码快照
    /// </summary>
    [SugarColumn(ColumnDescription = "源码快照", ColumnDataType = "text")]
    public string FilesJson { get; set; } = "[]";
    /// <summary>
    /// 失败原因
    /// </summary>
    [SugarColumn(ColumnDescription = "失败原因", ColumnDataType = "text")]
    public string Error { get; set; } = "";
    /// <summary>
    /// 操作完成时间
    /// </summary>
    [SugarColumn(ColumnDescription = "完成时间", ColumnDataType = "timestamp with time zone", IsNullable = true)]
    public DateTime? FinishedAt { get; set; }
}
