using API.Common.Dtos;
using API.Domains.SystemManagement.Entities;
// 公共基础复用 业务规则
using MiniExcelLibs;
using MiniExcelLibs.OpenXml;
using System.Data;
using FluentValidation;
using Mapster;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using API.Tools.Common;

namespace API.Common.Services;
/// <summary>
/// 公共业务服务的工作簿处理 包含本地化列名 映射校验和整批事务
/// </summary>
public partial class BaseService<TEntity, TDto>
{
    #region Excel 导入导出
    /// <summary>
    /// 公开字段同时用于前端查询和导入列选择
    /// </summary>
    /// <returns>字段定义</returns>
    public FieldDefinition[] Fields() => FieldCatalog.For(typeof(TEntity)).Where(x => ExposesField(x.Key)).Select(x => x with { Label = ApiMessages.Text(x.Label) }).ToArray();
    /// <summary>
    /// 检查文件大小并复制上传内容
    /// </summary>
    /// <param name="file">上传文件</param>
    /// <returns>可定位工作簿流</returns>
    private Task<MemoryStream> ReadFileAsync(IFormFile file) => WorkbookFiles.ReadAsync(file, Current.Options);
    /// <summary>
    /// 上传后自动解析首行 使用列坐标区分重复表头
    /// </summary>
    /// <param name="file">工作簿</param>
    /// <returns>来源列及目标字段</returns>
    public async Task<ImportPreview> PreviewAsync(IFormFile file)
    {
        if (!SupportsImport) throw new BusinessException("组织需要逐个创建独立数据库 不支持批量导入");
        using var memory = await ReadFileAsync(file);
        try
        {
            var sheet = ValidateWorkbook(memory);
            memory.Position = 0;
            var first = MiniExcel.Query(memory, false, sheetName: sheet).Cast<IDictionary<string, object>>().FirstOrDefault()
                ?? throw new BusinessException("工作簿没有表头");
            var fields = FieldCatalog.For(typeof(TEntity)).Where(field => field.Importable && ExposesField(field.Key)).ToArray();
            var columns = first.Select(x => new ImportSourceColumn(x.Key, Convert.ToString(x.Value, CultureInfo.InvariantCulture) ?? "", fields.Where(field => field.Key.Equals(Convert.ToString(x.Value), StringComparison.OrdinalIgnoreCase) || WorkbookFiles.Matches(field.Label, Convert.ToString(x.Value) ?? "")).Select(field => field.Key).ToArray())).ToArray();
            return new(columns, Fields().Where(x => x.Importable).ToArray(), Current.Options.MaxImportRows);
        }
        catch (BusinessException) { throw; }
        catch { throw new BusinessException("Excel 内容无法读取"); }
    }

    /// <summary>
    /// 导出当前数据范围中的数据 不导出密码 支持生成空模板
    /// </summary>
    /// <param name="template">是否只生成模板</param>
    /// <param name="query">当前列表字段过滤</param>
    /// <returns>Excel 文件内容</returns>
    public async Task<byte[]> ExportAsync(bool template = false, PageQuery? query = null)
    {
        if (template && !SupportsImport) throw new BusinessException("组织需要逐个创建独立数据库 不支持批量导入");
        ValidateQuery(query);
        var properties = ExcelProperties(template);
        var rows = template ? [] : await Repository.ListAsync(FieldCatalog.Predicate<TEntity>(query?.Filters, Current.Options), Current.Options.MaxExportRows + 1);
        if (rows.Count > Current.Options.MaxExportRows) throw new BusinessException("单次最多导出 {0} 行", HttpStatusCode.BadRequest, Current.Options.MaxExportRows);
        using var stream = new MemoryStream();
        // 字典逐行生成 只写入白名单字段 字符串按文本写入 不执行公式或读取本地路径
        var names = new Dictionary<string, Dictionary<string, string>>();
        if (!template)
            foreach (var property in properties)
                if (property.GetCustomAttribute<CodeReferenceAttribute>() is { } reference)
                    names[property.Name] = await (references ?? throw new BusinessException("模块缺少关联名称查询服务"))
                        .NamesAsync(reference.Resource, rows.Select(entity => Convert.ToString(typeof(TEntity).GetProperty(property.Name)!.GetValue(entity), CultureInfo.InvariantCulture) ?? ""));
        var labels = properties.ToDictionary(property => property.Name, property => ApiMessages.Text(FieldCatalog.Label(typeof(TEntity), property.Name)));
        if (labels.Values.Distinct(StringComparer.OrdinalIgnoreCase).Count() != labels.Count)
            throw new BusinessException("导出列名重复 请检查语言配置");
        var dtos = rows.Adapt<List<TDto>>();
        await EnrichAsync(dtos);
        var values = dtos.Select(dto =>
        {
            return properties.ToDictionary(property => labels[property.Name], property =>
            {
                var value = property.GetValue(dto);
                return (object)(names.TryGetValue(property.Name, out var lookup)
                    ? lookup.GetValueOrDefault(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "", "")
                    : WorkbookFiles.DisplayValue(value, FieldCatalog.Label(typeof(TEntity), property.Name)));
            });
        });
        var configuration = new OpenXmlConfiguration { EnableWriteFilePath = false, FreezeRowCount = 1 };
        if (rows.Count == 0)
        {
            // 空集合无法提供字典列结构 仅为表头建立空表 不装载业务数据
            using var headers = new DataTable();
            foreach (var property in properties) headers.Columns.Add(labels[property.Name], typeof(string));
            await MiniExcel.SaveAsAsync(stream, headers, sheetName: ApiMessages.Text("数据"), configuration: configuration);
        }
        else await MiniExcel.SaveAsAsync(stream, values, sheetName: ApiMessages.Text("数据"), configuration: configuration);
        return stream.ToArray();
    }
    /// <summary>
    /// 导入 Excel 按业务编码匹配更新或新增 整批失败回滚
    /// </summary>
    /// <param name="file">Excel 文件</param>
    /// <param name="resource">当前模块权限前缀</param>
    /// <param name="mapping">来源列与目标字段的一对一映射</param>
    /// <returns>成功保存数量</returns>
    public async Task<int> ImportAsync(IFormFile file, string resource, string mapping)
    {
        if (!SupportsImport) throw new BusinessException("组织需要逐个创建独立数据库 不支持批量导入");
        using var memory = await ReadFileAsync(file);
        List<TDto> inputs = [];
        HashSet<string> importedFields = [];
        try
        {
            var sheetName = ValidateWorkbook(memory);
            memory.Position = 0;
            // 不把首行直接映射成键 否则重复列可能被第三方库合并而无法校验
            using var rows = MiniExcel.Query(memory, useHeaderRow: false, sheetName: sheetName,
                excelType: ExcelType.XLSX, configuration: new OpenXmlConfiguration { IgnoreEmptyRows = false })
                .Cast<IDictionary<string, object>>().GetEnumerator();
            if (!rows.MoveNext()) throw new BusinessException("模板没有列名");
            var allowed = ExcelProperties(true).ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
            ImportColumnMapping[] pairs;
            try { pairs = JsonSerializer.Deserialize<ImportColumnMapping[]>(mapping, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? []; }
            catch (JsonException) { throw new BusinessException("导入列映射格式错误"); }
            if (pairs.Length == 0 || pairs.Length > allowed.Count || pairs.Select(x => x.SourceColumn).Distinct(StringComparer.OrdinalIgnoreCase).Count() != pairs.Length
                || pairs.Select(x => x.TargetField).Distinct(StringComparer.OrdinalIgnoreCase).Count() != pairs.Length)
                throw new BusinessException("导入列必须一对一匹配 不能重复来源列或目标字段");
            var headers = new Dictionary<string, PropertyInfo>();
            foreach (var pair in pairs)
            {
                if (!rows.Current.ContainsKey(pair.SourceColumn) || !allowed.TryGetValue(pair.TargetField, out var property)) throw new BusinessException("映射包含无效列或禁止导入的字段");
                headers.Add(pair.SourceColumn, property);
            }
            importedFields = headers.Values.Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
            var row = 1;
            while (rows.MoveNext())
            {
                row++;
                if (row > Current.Options.MaxImportRows + 1) throw new BusinessException("单次最多导入 {0} 行", HttpStatusCode.BadRequest, Current.Options.MaxImportRows);
                if (rows.Current.Values.All(value => string.IsNullOrWhiteSpace(Convert.ToString(value, CultureInfo.InvariantCulture)))) continue;
                var input = new TDto();
                foreach (var cell in rows.Current)
                {
                    var value = Convert.ToString(cell.Value, CultureInfo.InvariantCulture)?.Trim() ?? "";
                    if (value.Length == 0) continue;
                    if (!headers.TryGetValue(cell.Key, out var property)) continue;
                    var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                    try { property.SetValue(input, property.Name == "Gender" ? WorkbookFiles.Gender(value) : type == typeof(bool) ? WorkbookFiles.Boolean(value) : type.IsEnum ? WorkbookFiles.EnumValue(type, value) : Convert.ChangeType(value, type, CultureInfo.InvariantCulture)); }
                    catch (Exception error) when (error is FormatException or InvalidCastException or OverflowException or ArgumentException)
                    { throw new BusinessException("第 {0} 行 {1} 格式错误", HttpStatusCode.BadRequest, row, property.Name); }
                }
                // 在配置行数范围内验证全部数据 再开启整批事务
                inputs.Add(input);
            }
        }
        catch (BusinessException) { throw; }
        catch (ValidationException) { throw; }
        catch { throw new BusinessException("Excel 内容无法读取 请使用本接口模板"); }
        return await Unit.ExecuteAsync(async () =>
        {
            var accountKey = typeof(TEntity) == typeof(User);
            var codeProperty = typeof(TEntity).GetProperty(accountKey ? "UserName" : "Code");
            var inputCode = codeProperty is null ? null : typeof(TDto).GetProperty(codeProperty.Name);
            var seen = new HashSet<string>(accountKey ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            foreach (var input in inputs)
            {
                var code = (inputCode?.GetValue(input) as string)?.Trim();
                TEntity? existing = null;
                if (!string.IsNullOrWhiteSpace(code))
                {
                    if (!seen.Add(code)) throw new BusinessException("导入编码重复 {0}", HttpStatusCode.BadRequest, code);
                    var parameter = Expression.Parameter(typeof(TEntity), "row");
                    var member = Expression.Property(parameter, typeof(TEntity) == typeof(User) ? "NormalizedUserName" : codeProperty!.Name);
                    // 组织成员与共享账号按同一账号规则匹配 大小写差异不能重复新增成员
                    Expression key = member;
                    var predicate = Expression.Lambda<Func<TEntity, bool>>(Expression.Equal(key, Expression.Constant(accountKey ? code.ToUpperInvariant() : code)), parameter);
                    existing = (await Repository.ListAsync(predicate, 2)).SingleOrDefault();
                }
                if (existing is null) { await Current.RequireAsync(resource + ":create"); await CreateCoreAsync(input); }
                else { await Current.RequireAsync(resource + ":update"); await UpdateCoreAsync(existing.Id, input, importedFields); }
            }
            return inputs.Count;
        }, TransactionLockKey, catalog: UsesCatalog);
    }
    /// <summary>
    /// 检查压缩大小 首张工作表范围和公式 先阻止异常维度导致大量空行空列分配
    /// </summary>
    /// <param name="stream">上传文件流</param>
    /// <returns>首张工作表名称</returns>
    private string ValidateWorkbook(Stream stream) => WorkbookFiles.Validate(stream, Current.Options);
    /// <summary>
    /// Excel 白名单 不允许导入创建时间 允许模板填写初始密码
    /// </summary>
    /// <param name="template">是否生成导入模板</param>
    /// <returns>可用列</returns>
    private PropertyInfo[] ExcelProperties(bool template) => typeof(TDto).GetProperties()
        .Where(x => ExposesField(x.Name))
        .Where(x => x.Name != "Id" && !x.Name.EndsWith("Id", StringComparison.Ordinal) && (typeof(TEntity).GetProperty(x.Name) is not null || typeof(TEntity) == typeof(User) && (x.Name is "DepartmentCode" or "PositionCode" or "MembershipEnabled") || !template && x.GetCustomAttribute<System.ComponentModel.ReadOnlyAttribute>()?.IsReadOnly == true || x.Name == "Password" || template && typeof(TEntity) == typeof(User) && (x.Name is "DepartmentCode" or "PositionCode")) && x.Name != "Details" && x.Name != "DatabaseName" && (!template || x.Name != nameof(BaseDto.OrganizationId)) && x.Name != nameof(BaseDto.CreatedAt) && x.Name != nameof(BaseDto.UpdateByUserId) && x.Name != nameof(BaseDto.UpdatedAt) && (template || x.Name != "Password"))
        .Where(x => !template || !Attribute.IsDefined(typeof(TDto), typeof(GeneratedEntityAttribute)) || x.Name == "Id"
            || x.GetCustomAttributes(typeof(GeneratedWriteAttribute), false).Cast<GeneratedWriteAttribute>().Any(flags => flags.Create || flags.Edit))
        .OrderBy(x => x.Name == nameof(BaseDto.Id) ? 0 : 1).ToArray();
    #endregion
}
