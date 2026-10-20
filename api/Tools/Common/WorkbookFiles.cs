using System.ComponentModel;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
namespace API.Tools.Common;

/// <summary>
/// 统一工作簿读取和多语言值转换 不包含业务数据写入
/// </summary>
public static class WorkbookFiles
{
    /// <summary>
    /// 根据实体说明和导出模型生成固定字段对应的本地化表头
    /// </summary>
    /// <param name="entity">业务实体类型</param>
    /// <param name="fields">按导出顺序排列的字段白名单</param>
    /// <returns>仅含表头的工作表</returns>
    public static System.Data.DataTable Table<T>(Type entity, params string[] fields)
    {
        var table = new System.Data.DataTable();
        foreach (var field in fields)
        {
            var label = ApiMessages.Text(ColumnLabel<T>(entity, field));
            if (table.Columns.Contains(label)) throw new BusinessException("导出列名重复 请检查语言配置");
            table.Columns.Add(label, typeof(string));
        }
        return table;
    }

    /// <summary>
    /// 读取实体字段说明 合成字段由导出模型提供显示说明
    /// </summary>
    /// <param name="entity">业务实体类型</param>
    /// <param name="field">稳定字段标识</param>
    /// <returns>未翻译的元数据名称</returns>
    private static string ColumnLabel<T>(Type entity, string field)
    {
        var description = entity.GetProperty(field)?.GetCustomAttribute<SqlSugar.SugarColumn>()?.ColumnDescription;
        return !string.IsNullOrWhiteSpace(description) ? description
            : typeof(T).GetProperty(field)?.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName
                ?? throw new InvalidOperationException($"{typeof(T).Name}.{field} 缺少导出字段说明");
    }

    /// <summary>
    /// 为一次工作簿读取建立跨语言映射 不在逐行读取时重复反射和翻译
    /// </summary>
    /// <param name="entity">业务实体类型</param>
    /// <returns>将表头还原为稳定字段并拒绝歧义的行转换方法</returns>
    public static Func<IDictionary<string, object>, IDictionary<string, object>> Mapper<T>(Type entity)
    {
        var aliases = typeof(T).GetProperties().SelectMany(property =>
            ApiMessages.Aliases(ColumnLabel<T>(entity, property.Name))
                .Concat(ApiMessages.Aliases(property.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? property.Name))
                .Append(property.Name).Select(alias => (Alias: alias.Trim(), Field: property.Name)))
            .GroupBy(item => item.Alias, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Select(item => item.Field).Distinct().ToArray(), StringComparer.OrdinalIgnoreCase);
        return row =>
        {
            var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var cell in row)
            {
                if (!aliases.TryGetValue(cell.Key.Trim(), out var fields)) continue;
                if (fields.Length != 1 || !result.TryAdd(fields[0], cell.Value))
                    throw new BusinessException("导入列必须一对一匹配 不能重复来源列或目标字段");
            }
            return result;
        };
    }

    /// <summary>
    /// 同时识别原始说明和所有内置及当前组织语言别名
    /// </summary>
    /// <param name="source">元数据说明</param>
    /// <param name="value">输入显示值</param>
    /// <returns>是否匹配</returns>
    public static bool Matches(string source, string value) => ApiMessages.Aliases(source).Any(alias => alias.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// 在 MiniExcel 合并同名表头前按列坐标检查重复映射
    /// </summary>
    /// <param name="stream">已完成安全校验的工作簿</param>
    /// <param name="sheet">实际工作表名称</param>
    /// <param name="map">本次读取的字段映射</param>
    public static void ValidateHeaders(Stream stream, string sheet, Func<IDictionary<string, object>, IDictionary<string, object>> map)
    {
        stream.Position = 0;
        var first = MiniExcelLibs.MiniExcel.Query(stream, useHeaderRow: false, sheetName: sheet)
            .Cast<IDictionary<string, object>>().FirstOrDefault() ?? throw new BusinessException("工作簿没有表头");
        var fields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in first.Values)
        {
            var header = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            foreach (var field in map(new Dictionary<string, object> { [header] = "" }).Keys)
                if (!fields.Add(field)) throw new BusinessException("导入列必须一对一匹配 不能重复来源列或目标字段");
        }
        if (fields.Count == 0) throw new BusinessException("工作簿没有表头");
        stream.Position = 0;
    }

    /// <summary>
    /// 识别多语言工作表名称且拒绝重复命名
    /// </summary>
    /// <param name="sheets">工作簿中的名称</param>
    /// <param name="source">工作表原始名称</param>
    /// <returns>实际名称或空值</returns>
    public static string? Sheet(IEnumerable<string> sheets, string source)
    {
        var matches = sheets.Where(name => Matches(source, name)).ToArray();
        if (matches.Length > 1) throw new BusinessException("导入列必须一对一匹配 不能重复来源列或目标字段");
        return matches.SingleOrDefault();
    }
    /// <summary>
    /// 限制上传大小并读取标准工作簿
    /// </summary>
    /// <param name="file">上传工作簿</param>
    /// <param name="options">本次请求的运行限制</param>
    /// <returns>从起始位置读取的工作簿流</returns>
    public static async Task<MemoryStream> ReadAsync(IFormFile file, FrameworkOptions options)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (file.Length <= 0 || file.Length > options.MaxUploadBytes || extension != ".xlsx")
            throw new BusinessException("请选择不超过 {0} MB 的 xlsx 文件", HttpStatusCode.BadRequest, options.MaxUploadBytes / 1048576);
        var stream = new MemoryStream();
        try
        {
            await using var input = file.OpenReadStream();
            await API.Infrastructure.StorageCopy.CopyAsync(input, stream, options.MaxUploadBytes, CancellationToken.None);
            stream.Position = 0;
            return stream;
        }
        catch { stream.Dispose(); throw; }
    }

    /// <summary>
    /// 校验解压容量 首表关系 公式和行列范围
    /// </summary>
    /// <param name="stream">工作簿流</param>
    /// <param name="options">当前运行限制</param>
    /// <param name="sheetName">需要校验的工作表 为空时使用首表</param>
    /// <returns>工作表名称</returns>
    public static string Validate(Stream stream, FrameworkOptions options, string? sheetName = null)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, true);
        if (zip.Entries.Count > options.MaxWorkbookEntries || zip.Entries.Sum(entry => entry.Length) > options.MaxExpandedBytes)
            throw new BusinessException("工作簿内容过大");
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = options.MaxExpandedBytes };
        XNamespace main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XNamespace relationship = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XNamespace package = "http://schemas.openxmlformats.org/package/2006/relationships";
        using var workbookStream = (zip.GetEntry("xl/workbook.xml") ?? throw new BusinessException("缺少工作簿信息")).Open();
        using var workbookReader = XmlReader.Create(workbookStream, settings);
        var sheet = XDocument.Load(workbookReader).Descendants(main + "sheet").FirstOrDefault(element => sheetName == null || (string?)element.Attribute("name") == sheetName)
            ?? throw new BusinessException("工作簿没有工作表");
        using var relationshipsStream = (zip.GetEntry("xl/_rels/workbook.xml.rels") ?? throw new BusinessException("缺少工作表关系")).Open();
        using var relationshipsReader = XmlReader.Create(relationshipsStream, settings);
        var link = XDocument.Load(relationshipsReader).Descendants(package + "Relationship")
            .SingleOrDefault(element => (string?)element.Attribute("Id") == (string?)sheet.Attribute(relationship + "id"));
        var target = (string?)link?.Attribute("Target");
        if (string.IsNullOrEmpty(target) || (string?)link?.Attribute("TargetMode") == "External")
            throw new BusinessException("工作表关系无效");
        var location = new Uri(new Uri("https://workbook.invalid/xl/workbook.xml"), target);
        if (location.Host != "workbook.invalid") throw new BusinessException("工作表关系无效");
        using var worksheet = (zip.GetEntry(Uri.UnescapeDataString(location.AbsolutePath.TrimStart('/')))
            ?? throw new BusinessException("工作表不存在")).Open();
        using var reader = XmlReader.Create(worksheet, settings);
        var maxColumns = options.MaxImportColumns;
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element || reader.NamespaceURI != main.NamespaceName) continue;
            if (reader.LocalName == "f") throw new BusinessException("工作表不能包含公式");
            if (reader.LocalName == "row" && int.TryParse(reader.GetAttribute("r"), out var row) && row > options.MaxImportRows + 1)
                throw new BusinessException("单次最多导入 {0} 行", HttpStatusCode.BadRequest, options.MaxImportRows);
            if (reader.LocalName is "c" or "dimension")
            {
                var reference = reader.GetAttribute(reader.LocalName == "c" ? "r" : "ref");
                foreach (var address in (reference ?? "").Split(':'))
                {
                    var column = 0;
                    var index = 0;
                    while (index < address.Length && address[index] is >= 'A' and <= 'Z')
                        column = checked(column * 26 + address[index++] - 'A' + 1);
                    if (column > maxColumns) throw new BusinessException("工作表列数超出模板范围");
                    if (int.TryParse(address.AsSpan(index), out var number) && number > options.MaxImportRows + 1)
                        throw new BusinessException("单次最多导入 {0} 行", HttpStatusCode.BadRequest, options.MaxImportRows);
                }
            }
        }
        return (string?)sheet.Attribute("name") ?? throw new BusinessException("工作表名称无效");
    }

    /// <summary>
    /// 接受各语言导出状态以及常用布尔编码
    /// </summary>
    /// <param name="text">单元格内容</param>
    /// <returns>布尔值</returns>
    public static bool Boolean(string text) => text.Trim().ToLowerInvariant() switch
    {
        "true" or "1" => true,
        _ when Matches("是", text) || Matches("启用", text) => true,
        "false" or "0" => false,
        _ when Matches("否", text) || Matches("停用", text) => false,
        _ => throw new FormatException("布尔值无效")
    };

    /// <summary>
    /// 按请求语言导出可读状态及枚举说明
    /// </summary>
    /// <param name="value">原始值</param>
    /// <param name="label">列元数据名称</param>
    /// <returns>单元格文本</returns>
    public static string DisplayValue(object? value, string label) => value switch
    {
        string gender when label == "性别" => ApiMessages.Text(gender switch { "male" => "男", "female" => "女", "" => "未设置", _ => gender }),
        bool flag => ApiMessages.Text(label.Contains("启用", StringComparison.Ordinal) ? flag ? "启用" : "停用" : flag ? "是" : "否"),
        Enum item => ApiMessages.Text(item.GetType().GetField(item.ToString())?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? item.ToString()),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
    };

    /// <summary>
    /// 将各语言枚举说明或原始编码还原为枚举值
    /// </summary>
    /// <param name="type">已注册枚举类型</param>
    /// <param name="value">工作簿单元格值</param>
    /// <returns>枚举值</returns>
    public static object EnumValue(Type type, string value)
    {
        var field = type.GetFields().FirstOrDefault(item => item.GetCustomAttribute<DescriptionAttribute>() is { } label && Matches(label.Description, value));
        return field?.GetValue(null) ?? Enum.Parse(type, value, true);
    }
    /// <summary>
    /// 将各语言性别说明还原为稳定编码
    /// </summary>
    /// <param name="value">单元格内容</param>
    /// <returns>性别编码</returns>
    public static string Gender(string value) => Matches("男", value) ? "male" : Matches("女", value) ? "female" : Matches("未设置", value) ? "" : value;

    /// <summary>
    /// 按单元格容量分段文本 不截断字符的代理对
    /// </summary>
    /// <param name="value">完整正文或编码内容</param>
    /// <returns>可按原顺序还原的文本分段</returns>
    public static IEnumerable<string> TextChunks(string value)
    {
        for (var offset = 0; offset < value.Length;)
        {
            var length = Math.Min(30000, value.Length - offset);
            if (offset + length < value.Length && char.IsHighSurrogate(value[offset + length - 1])) length--;
            yield return value.Substring(offset, length);
            offset += length;
        }
    }
}
