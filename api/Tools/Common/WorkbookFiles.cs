using System.ComponentModel;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
namespace API.Tools.Common;

/// <summary>
/// 统一工作簿读取和中文值转换 不包含业务数据写入
/// </summary>
public static class WorkbookFiles
{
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
    /// 接受导出的中文状态以及常用布尔编码
    /// </summary>
    /// <param name="text">单元格内容</param>
    /// <returns>布尔值</returns>
    public static bool Boolean(string text) => text.Trim().ToLowerInvariant() switch
    {
        "true" or "1" or "是" or "启用" => true,
        "false" or "0" or "否" or "停用" => false,
        _ => throw new FormatException("布尔值无效")
    };

    /// <summary>
    /// 导出可读中文状态及枚举说明
    /// </summary>
    /// <param name="value">原始值</param>
    /// <param name="label">列中文名称</param>
    /// <returns>单元格文本</returns>
    public static string DisplayValue(object? value, string label) => value switch
    {
        string gender when label == "性别" => gender switch { "male" => "男", "female" => "女", "" => "未设置", _ => gender },
        bool flag => label.Contains("启用", StringComparison.Ordinal) ? flag ? "启用" : "停用" : flag ? "是" : "否",
        Enum item => item.GetType().GetField(item.ToString())?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? item.ToString(),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
    };

    /// <summary>
    /// 将枚举中文说明或原始编码还原为枚举值
    /// </summary>
    /// <param name="type">已注册枚举类型</param>
    /// <param name="value">工作簿单元格值</param>
    /// <returns>枚举值</returns>
    public static object EnumValue(Type type, string value)
    {
        var field = type.GetFields().FirstOrDefault(item => item.GetCustomAttribute<DescriptionAttribute>()?.Description == value);
        return field?.GetValue(null) ?? Enum.Parse(type, value, true);
    }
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
