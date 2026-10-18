using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Common.Dtos;

/// <summary>
/// 一对一导入映射
/// </summary>
/// <param name="SourceColumn">来源列坐标</param>
/// <param name="TargetField">目标公开字段</param>
public sealed record ImportColumnMapping(string SourceColumn, string TargetField);
