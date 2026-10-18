using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Common.Dtos;

/// <summary>
/// 工作簿来源列 以坐标而不是名称识别 防止重复表头混淆
/// </summary>
/// <param name="Column">列坐标</param>
/// <param name="Label">表头内容</param>
public sealed record ImportSourceColumn(string Column, string Label);
