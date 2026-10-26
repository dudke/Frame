// 页面路由 /platform/code-generator
using API.Domains.Platform.Dtos;
using API.Tools.Common;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace API.Domains.Platform.Services;

/// <summary>
/// 代码生成的字段和结构校验 与主服务共用业务状态
/// </summary>
public sealed partial class CodeGeneratorService
{
    /// <summary>
    /// 校验并转换默认常量 不接受数据库表达式或可执行代码
    /// </summary>
    /// <param name="field">业务字段</param>
    /// <returns>类型匹配的默认常量</returns>
    private static object? DefaultConstant(GeneratorField field)
    {
        var value = field.DefaultValue;
        if (value is null) return null;
        if (value.Contains('\0')) throw new BusinessException("默认值不能包含空字符");
        if (field.Type == "NAME")
        {
            if (field.Name == "code" && (string.IsNullOrWhiteSpace(value) || value.Length > 100))
                throw new BusinessException("编码默认值不能为空或超过一百字符");
            return value;
        }
        if (field.Type == "INT" && int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer)) return integer;
        if (field.Type == "DECIMAL" && Regex.IsMatch(value, @"^[+-]?\d+(?:\.\d{1,6})?$")
            && decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            && number > -1000000000000m && number < 1000000000000m) return number;
        if (field.Type == "BOOL" && bool.TryParse(value, out var boolean)) return boolean;
        if (field.Type == "DATE" && Regex.IsMatch(value, @"^\d{4}-\d{2}-\d{2}T.*(?:Z|[+-]\d{2}:\d{2})$")
            && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date.UtcDateTime;
        throw new BusinessException("默认值与字段类型不匹配 {0} 日期必须带时区 不支持函数表达式", HttpStatusCode.BadRequest, field.Name);
    }

    /// <summary>
    /// 将已验证常量编码为数据库默认值
    /// </summary>
    /// <param name="field">业务字段</param>
    /// <returns>安全常量表达式</returns>
    private static string SqlDefault(GeneratorField field)
    {
        var value = DefaultConstant(field);
        var text = value is DateTime date ? date.ToString("O", CultureInfo.InvariantCulture)
            : value is bool boolean ? (boolean ? "true" : "false")
            : value is IFormattable number ? number.ToString(null, CultureInfo.InvariantCulture) : (string?)value ?? "";
        // 显式转换常量 避免驱动把文本中的函数名解释为默认函数
        return "CAST('" + text.Replace("'", "''") + "' AS " + Types[field.Type].Db + ")";
    }

    /// <summary>
    /// 实体和入参使用同一默认值 省略字段时保持一致
    /// </summary>
    /// <param name="field">业务字段</param>
    /// <returns>属性初始化源码</returns>
    private static string Initializer(GeneratorField field)
    {
        var value = DefaultConstant(field);
        if (value is null) return field.Type == "NAME" && !field.Nullable ? " = \"\";" : "";
        var literal = value switch
        {
            string text => Quote(text),
            DateTime date => $"DateTime.Parse({Quote(date.ToString("O", CultureInfo.InvariantCulture))}, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind)",
            decimal number => number.ToString(CultureInfo.InvariantCulture) + "m",
            _ => JsonSerializer.Serialize(value)
        };
        return " = " + literal + ";";
    }

}
