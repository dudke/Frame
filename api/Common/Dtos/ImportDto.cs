using API.Tools.Common;

namespace API.Common.Dtos;

/// <summary>
/// 工作簿来源列 以坐标而不是名称识别 防止重复表头混淆
/// </summary>
/// <param name="Column">列坐标</param>
/// <param name="Label">表头内容</param>
/// <param name="TargetFields">匹配所有语言后的候选字段 只有唯一匹配才自动选择</param>
public sealed record ImportSourceColumn(string Column, string Label, string[] TargetFields);

/// <summary>
/// 一对一导入映射
/// </summary>
/// <param name="SourceColumn">来源列坐标</param>
/// <param name="TargetField">目标公开字段</param>
public sealed record ImportColumnMapping(string SourceColumn, string TargetField);

/// <summary>
/// 导入预览 不缓存上传文件或解析数据
/// </summary>
/// <param name="Columns">来源列</param>
/// <param name="Fields">允许导入的目标字段</param>
/// <param name="MaxRows">数据行数上限</param>
public sealed record ImportPreview(ImportSourceColumn[] Columns, FieldDefinition[] Fields, int MaxRows);
