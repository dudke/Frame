using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Common.Dtos;

/// <summary>
/// 导入预览 不缓存上传文件或解析数据
/// </summary>
/// <param name="Columns">来源列</param>
/// <param name="Fields">允许导入的目标字段</param>
/// <param name="MaxRows">数据行数上限</param>
public sealed record ImportPreview(ImportSourceColumn[] Columns, FieldDefinition[] Fields, int MaxRows);
