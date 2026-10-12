// 公共契约 响应 分页 查询及序列化
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace API.Tools.Common;
/// <summary>
/// 将六十四位整数写成字符串 避免 JavaScript 和 Excel 之外的前端丢失雪花标识精度
/// </summary>
public sealed class SnowflakeJsonConverter : JsonConverter<long>
{
    /// <summary>
    /// 兼容字符串和整数入参 不接受小数及溢出值
    /// </summary>
    /// <param name="reader">JSON 读取器</param>
    /// <param name="typeToConvert">目标类型</param>
    /// <param name="options">序列化设置</param>
    /// <returns>精确的六十四位整数</returns>
    public override long Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var number)) return number;
        if (reader.TokenType == JsonTokenType.String && long.TryParse(reader.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)) return value;
        throw new JsonException("标识必须为有效的六十四位整数或整数字符串");
    }
    /// <summary>
    /// 以十进制字符串返回完整整数
    /// </summary>
    /// <param name="writer">JSON 写入器</param>
    /// <param name="value">原始整数</param>
    /// <param name="options">序列化设置</param>
    public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
}
