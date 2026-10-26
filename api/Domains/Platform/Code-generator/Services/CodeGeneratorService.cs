// 页面路由 /platform/code-generator
using API.Domains.Platform.Dtos;
using API.Authentication.Services;
using API.Common.Controllers;
using API.Common.Dtos;
using API.Common.Entities;
using API.Common.Repositories;
using API.Common.Services;
using API.Domains.Platform.Entities;
using API.Domains.Platform.Repositories;
using API.Domains.SystemManagement.Entities;
// 系统管理代码生成 参数验证与前后端模板
using API.Tools.Common;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace API.Domains.Platform.Services;

/// <summary>
/// 手工表结构代码生成 复用公共三层能力 不执行用户输入的代码或数据库语句
/// </summary>
/// <param name="repository">源码仓储</param>
/// <param name="menus">菜单仓储</param>
/// <param name="current">当前登录者</param>
/// <param name="unit">组织库事务</param>
/// <param name="configuration">生成配置</param>
/// <param name="logger">历史记录异常日志</param>
public sealed partial class CodeGeneratorService(CodeGeneratorRepository repository, IRepository<Menu> menus, CurrentUser current,
    DatabaseUnitOfWork unit, IConfiguration configuration, ILogger<CodeGeneratorService> logger)
{
    /// <summary>
    /// 统一生成页面名称的维护后缀
    /// </summary>
    /// <param name="title">功能名称</param>
    /// <returns>维护页面标题</returns>
    private static string MaintenanceTitle(string title) => title.EndsWith("维护") ? title : (title.EndsWith("管理") ? title[..^2] : title) + "维护";
    /// <summary>
    /// 框架维护的字段名 禁止业务字段重复声明
    /// </summary>
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
        { "id", "organization_id", "created_at", "updated_at", "created_by_user_id", "update_by_user_id", "is_deleted", "master_id", "details" };
    /// <summary>
    /// 可生成的字段类型及数据库、界面、查询类型映射
    /// </summary>
    private static readonly Dictionary<string, (string Cs, string Db, string Ui, string Query)> Types = new()
    {
        ["NAME"] = ("string", "text", "text", "text"), ["DATE"] = ("DateTime", "timestamp with time zone", "date", "date"),
        ["INT"] = ("int", "integer", "number", "number"), ["DECIMAL"] = ("decimal", "numeric(18,6)", "number", "number"),
        ["BOOL"] = ("bool", "boolean", "switch", "boolean")
    };
    /// <summary>
    /// 验证代码生成开关与平台管理员权限
    /// </summary>
    private void RequireEnabled()
    {
        if (!current.IsAdministrator) throw new BusinessException("只有全局管理员可以生成代码", HttpStatusCode.Forbidden);
        if (!configuration.GetValue<bool>("CodeGeneration:Enabled"))
            throw new BusinessException("代码生成未启用", HttpStatusCode.Forbidden);
    }
    /// <summary>
    /// 前端开发服务器发现新文件刷新页面后查询生成状态
    /// </summary>
    /// <param name="tableName">手工表名</param>
    /// <returns>源码是否已完成生成</returns>
    public async Task<bool> StatusAsync(string tableName)
    {
        RequireEnabled();
        if (string.IsNullOrEmpty(tableName) || tableName.Length > configuration.GetValue<int>("CodeGeneration:IdentifierMaxLength") || !Regex.IsMatch(tableName, "^[a-z][a-z0-9]*(?:_[a-z0-9]+)+$"))
            throw new BusinessException("表名格式无效");
        var resource = Resource(tableName);
        return repository.DefinitionExists(resource) && await repository.CompletedAsync(current.OrganizationId, tableName);
    }
    /// <summary>
    /// 分页读取当前组织的操作历史
    /// </summary>
    /// <param name="input">分页条件</param>
    /// <returns>历史概要</returns>
    public Task<PageResponse<CodeGenerationHistory>> HistoryAsync(PageQuery input)
    {
        RequireEnabled();
        input.EnsureValid();
        if (input.PageSize > current.Options.MaxPageSize) throw new BusinessException("每页数量超过配置上限");
        if (!string.IsNullOrWhiteSpace(input.Filters))
        {
            FieldFilter[] filters;
            try { filters = JsonSerializer.Deserialize<FieldFilter[]>(input.Filters, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? []; }
            catch (JsonException) { throw new BusinessException("字段查询格式错误"); }
            string[] allowed = ["tableName", "description", "action", "status", "createMenu", "createdAt"];
            if (filters.Any(filter => filter is null || !allowed.Contains(filter.Field))) throw new BusinessException("不支持的历史查询字段");
        }
        return repository.HistoryAsync(current.OrganizationId, input);
    }
    /// <summary>
    /// 删除当前组织已完成的历史 保留生成结果
    /// </summary>
    /// <param name="id">历史记录标识</param>
    /// <returns>删除任务</returns>
    public async Task DeleteHistoryAsync(long id)
    {
        RequireEnabled();
        var record = await repository.GetHistoryAsync(id) ?? throw new BusinessException("历史记录不存在", HttpStatusCode.NotFound);
        if (record.OrganizationId != current.OrganizationId) throw new BusinessException("历史记录不存在", HttpStatusCode.NotFound);
        if (record.Status == "running") throw new BusinessException("正在生成的记录不能删除");
        record.UpdateByUserId = current.Id;
        await repository.DeleteHistoryAsync(record);
    }

    /// <summary>
    /// 读取历史结构和前后端源码 不受后来源码变动影响
    /// </summary>
    /// <param name="id">历史标识</param>
    /// <returns>快照详情</returns>
    public async Task<GeneratorHistoryDetail> HistoryDetailAsync(long id)
    {
        RequireEnabled();
        var record = await repository.GetHistoryAsync(id) ?? throw new BusinessException("历史记录不存在", HttpStatusCode.NotFound);
        var input = JsonSerializer.Deserialize<GeneratorInput>(record.InputJson) ?? new GeneratorInput();
        var files = JsonSerializer.Deserialize<List<GeneratedFile>>(record.FilesJson) ?? [];
        record.InputJson = "";
        record.FilesJson = "";
        return new(record, input, files);
    }
    /// <summary>
    /// 保存每次操作的输入及执行结果 生成成功记录与菜单在同一事务内提交
    /// </summary>
    /// <typeparam name="T">操作返回类型</typeparam>
    /// <param name="input">手工结构</param>
    /// <param name="action">操作名称</param>
    /// <param name="execute">实际操作</param>
    /// <returns>操作结果</returns>
    private async Task<T> RecordedAsync<T>(GeneratorInput input, string action, Func<CodeGenerationHistory, Task<T>> execute)
    {
        RequireEnabled();
        var record = new CodeGenerationHistory { TableName = (input.TableName ?? "")[..Math.Min(input.TableName?.Length ?? 0, 50)],
            Description = (input.Description ?? "")[..Math.Min(input.Description?.Length ?? 0, 100)], Action = action,
            CreateMenu = input.CreateMenu, OrganizationId = current.OrganizationId, CreatedByUserId = current.Id,
            InputJson = JsonSerializer.Serialize(input) };
        await repository.InsertHistoryAsync(record);
        try
        {
            var result = await execute(record);
            if (record.Status != "success")
            {
                record.Status = "success";
                record.FinishedAt = DateTime.UtcNow;
                await repository.UpdateHistoryAsync(record);
            }
            return result;
        }
        catch (Exception error)
        {
            record.Status = "failed";
            record.Error = error is BusinessException ? error.Message : "操作失败 请查看服务日志";
            record.FinishedAt = DateTime.UtcNow;
            try { await repository.UpdateHistoryAsync(record); }
            catch (Exception persistenceError) { logger.LogError(persistenceError, "代码生成失败结果记录异常 {Id}", record.Id); }
            throw;
        }
    }
    /// <summary>
    /// 校验手工结构并构建文件预览
    /// </summary>
    /// <param name="input">表定义</param>
    /// <returns>前后端源码列表</returns>
    public Task<List<GeneratedFile>> PreviewAsync(GeneratorInput input) => RecordedAsync(input, "preview", async record =>
    {
        var files = await PrepareAsync(input, record);
        return files;
    });
    /// <summary>
    /// 校验结构并构建快照 生成操作复用但不重复新增预览记录
    /// </summary>
    /// <param name="input">手工结构</param>
    /// <param name="record">保存本次操作已构建的源码</param>
    /// <returns>文件集合</returns>
    private async Task<List<GeneratedFile>> PrepareAsync(GeneratorInput input, CodeGenerationHistory record)
    {
        RequireEnabled();
        if (input.TableName is null || input.Description is null || input.Fields is null || input.DetailTableName is null || input.DetailDescription is null
            || input.DetailFields is null || input.Remark is null || input.EnglishName is null || input.IndexFields is null || input.DetailIndexFields is null) throw new BusinessException("生成参数不能为空");
        ValidateTable(input.TableName, input.Description, input.Fields);
        ValidateIndexes(input.IndexFields, input.Fields, false);
        if (input.Remark.Length > configuration.GetValue<int>("CodeGeneration:RemarkMaxLength") || input.EnglishName.Length > configuration.GetValue<int>("CodeGeneration:DescriptionMaxLength")) throw new BusinessException("备注或英文名称过长");
        if (input.CreateMenu)
        {
            var parent = input.ParentMenuId.HasValue ? await menus.GetAsync(input.ParentMenuId.Value) : null;
            if (parent is null || !parent.Enabled || parent.Kind == "button") throw new BusinessException("请选择当前组织内启用的目录或页面作为上级菜单");
        }
        if (input.DetailTableName.Length > 0)
        {
            ValidateTable(input.DetailTableName, input.DetailDescription, input.DetailFields);
            ValidateIndexes(input.DetailIndexFields, input.DetailFields, true);
            if (input.DetailTableName == input.TableName) throw new BusinessException("主表与子表名称不能相同");
        }
        else if (input.DetailFields.Count > 0 || input.DetailIndexFields.Count > 0) throw new BusinessException("有明细字段时必须填写子表名称");
        foreach (var table in new[] { input.TableName, input.DetailTableName }.Where(x => x.Length > 0))
            if (await repository.TableExistsAsync(table, !input.IsBusinessTable)) throw new BusinessException("数据库已存在同名表 不覆盖 {0}", HttpStatusCode.Conflict, table);
        var (domainName, groupName) = await ResolveDomainAsync(input);
        var files = Build(input, domainName, groupName);
        record.FilesJson = JsonSerializer.Serialize(files);
        repository.Check(files);
        return files;
    }
    /// <summary>
    /// 根据所选菜单的一级目录确定业务域 无菜单时使用表名前缀
    /// </summary>
    /// <param name="input">代码生成参数</param>
    /// <returns>业务域名称与一级菜单名称</returns>
    private async Task<(string DomainName, string GroupName)> ResolveDomainAsync(GeneratorInput input)
    {
        var code = input.TableName.Split('_')[0];
        var groupName = input.Description;
        if (input.ParentMenuId is long parentId)
        {
            var seen = new HashSet<long>();
            while (true)
            {
                if (!seen.Add(parentId)) throw new BusinessException("上级关系不能形成循环");
                var menu = await menus.GetAsync(parentId);
                if (menu is null || !menu.Enabled || menu.Kind == "button")
                    throw new BusinessException("请选择当前组织内启用的目录或页面作为上级菜单");
                if (menu.ParentId is long next) { parentId = next; continue; }
                code = menu.Code;
                groupName = menu.Name;
                break;
            }
        }
        if (!Regex.IsMatch(code, "^[a-z][a-z0-9]*(?:[-_][a-z0-9]+)*$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100))
            || code.Length > 50) throw new BusinessException("表名格式无效");
        var domainName = code switch
        {
            "platform" => "Platform",
            "system" => "SystemManagement",
            "organization" => "OrganizationManagement",
            "logs" => "Logs",
            "configuration-functions" => "Configuration",
            _ => Pascal(code.Replace('-', '_'))
        };
        return (domainName, groupName);
    }
    /// <summary>
    /// 将业务域名称映射到菜单模块路径
    /// </summary>
    /// <param name="domainName">业务域名称</param>
    /// <returns>菜单及前端目录模块名</returns>
    private static string DomainPath(string domainName) => domainName switch
    {
        "SystemManagement" => "system",
        "OrganizationManagement" => "organization",
        _ => Regex.Replace(domainName, "(?<!^)([A-Z])", "-$1", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)).ToLowerInvariant()
    };

    /// <summary>
    /// 写入预览对应的源码并创建页面及动作菜单 代码重启后生效
    /// </summary>
    /// <param name="input">手工表定义</param>
    /// <returns>新增文件路径</returns>
    public Task<string[]> GenerateAsync(GeneratorInput input) => RecordedAsync(input, "generate", async record =>
    {
        var files = await PrepareAsync(input, record);
        await repository.WriteAsync(files, async () => await unit.ExecuteAsync(async () =>
        {
            if (input.CreateMenu)
            {
                // 与菜单管理共用事务锁 避免上级被并发删除
                var parent = input.ParentMenuId.HasValue ? await menus.GetAsync(input.ParentMenuId.Value) : null;
                if (parent is null || !parent.Enabled || parent.Kind == "button") throw new BusinessException("上级菜单已失效", HttpStatusCode.Conflict);
                var resource = Resource(input.TableName);
                if (await menus.AnyAsync(x => x.Code == resource)) throw new BusinessException("菜单编码已被使用", HttpStatusCode.Conflict);
                var (domainName, _) = await ResolveDomainAsync(input);
                var page = new Menu { Name = MaintenanceTitle(input.Description), Code = resource, Path = "/" + DomainPath(domainName) + "/" + resource, Kind = "menu",
                    ParentId = parent.Id, PermissionCode = resource + ":read", OrganizationId = current.OrganizationId, CreatedByUserId = current.Id };
                page.Component = DatabaseSeeder.PageComponent(page.Path);
                await menus.InsertAsync(page);
                foreach (var (action, label) in new[] { ("create", "新增"), ("update", "编辑"), ("delete", "删除"), ("export", "导出"), ("import", "导入") })
                {
                    if (action == "import" && input.DetailTableName.Length > 0) continue;
                    await menus.InsertAsync(new Menu { Name = label, Code = resource + ":" + action, PermissionCode = resource + ":" + action,
                        ParentId = page.Id, Kind = "button", OrganizationId = current.OrganizationId, CreatedByUserId = current.Id });
                }
            }
            record.Status = "success";
            record.FinishedAt = DateTime.UtcNow;
            await repository.UpdateHistoryAsync(record);
            return true;
        }, "management:" + current.OrganizationId));
        return files.Select(x => x.Path).ToArray();
    });
    /// <summary>
    /// 联合索引只允许当前表真实字段 禁止注入未知标识符
    /// </summary>
    /// <param name="indexes">按选择顺序排列的索引字段</param>
    /// <param name="fields">业务字段</param>
    /// <param name="detail">是否子表</param>
    private static void ValidateIndexes(List<string> indexes, List<GeneratorField> fields, bool detail)
    {
        var allowed = fields.Select(field => field.Name).Concat(new[]
            { "id", "organization_id", "created_at", "updated_at", "created_by_user_id", "update_by_user_id", "is_deleted" }).ToHashSet(StringComparer.Ordinal);
        if (detail) allowed.Add("master_id");
        if (indexes.Count > 32 || indexes.Distinct(StringComparer.Ordinal).Count() != indexes.Count || indexes.Any(name => name is null || !allowed.Contains(name)))
            throw new BusinessException("索引字段必须来自当前表且不能重复 最多三十二个字段");
    }
    /// <summary>
    /// 校验标识符及类型 阻止路径与源码注入
    /// </summary>
    /// <param name="name">表名称</param>
    /// <param name="description">中文描述</param>
    /// <param name="fields">字段集合</param>
    private void ValidateTable(string name, string description, List<GeneratorField> fields)
    {
        if (!Regex.IsMatch(name, "^[a-z][a-z0-9]*(?:_[a-z0-9]+)+$") || name.Length > configuration.GetValue<int>("CodeGeneration:IdentifierMaxLength"))
            throw new BusinessException("表名必须包含模块前缀 使用小写字母数字及单下划线 长度须符合配置限制");
        if (typeof(BaseEntity).Assembly.GetTypes().Any(type => type.Name == Pascal(name) || type.Name == Pascal(name) + "Dto"
            || type.Name == Pascal(name) + "Controller" || type.Name == Pascal(name) + "Service" || type.Name == Pascal(name) + "Repository"))
            throw new BusinessException("生成名称与已有类型冲突 {0}", HttpStatusCode.Conflict, name);
        ValidateDescription(description);
        var maximum = configuration.GetValue<int>("CodeGeneration:MaxFields");
        if (maximum < 1 || fields.Count < 1 || fields.Count > maximum) throw new BusinessException("字段数量超过代码生成配置范围");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in fields)
        {
            if (field is null || field.Name is null || field.Type is null || field.Description is null || field.QueryType is null || field.EnglishName is null || field.ReferenceResource is null) throw new BusinessException("字段参数不能为空");
            if (!Regex.IsMatch(field.Name, "^[a-z][a-z0-9]*(?:_[a-z0-9]+)*$") || field.Name.Length > configuration.GetValue<int>("CodeGeneration:IdentifierMaxLength") || Reserved.Contains(field.Name)
                || !names.Add(Pascal(field.Name)) || Pascal(field.Name) == Pascal(name)) throw new BusinessException("字段名称无效 重复或与公共字段冲突 {0}", HttpStatusCode.BadRequest, field.Name);
            ValidateDescription(field.Description);
            if (field.Name == "code" && (field.Type != "NAME" || field.Nullable))
                throw new BusinessException("编码字段必须是不可为空的 NAME 类型");
            if (!Types.ContainsKey(field.Type)) throw new BusinessException("不支持的字段类型 {0}", HttpStatusCode.BadRequest, field.Type);
            if (field.EnglishName.Length > configuration.GetValue<int>("CodeGeneration:DescriptionMaxLength")) throw new BusinessException("英文字段名称过长");
            var queryType = Types[field.Type].Query;
            if (field.QueryType.Length > 0 && field.QueryType != queryType) throw new BusinessException("查询类型必须与存储类型一致 {0}", HttpStatusCode.BadRequest, field.Name);
            if (field.IsPrimaryKey) throw new BusinessException("主键固定为框架生成的 id 雪花主键");
            if (field.ReferenceResource.Length > 0 && (field.Type != "NAME" || !Regex.IsMatch(field.ReferenceResource, "^[a-z][a-z0-9-]{0,99}$")))
                throw new BusinessException("编码关联字段必须是 NAME 且指定有效资源编码");
            _ = DefaultConstant(field);
            if (!field.Nullable && !field.Create && field.DefaultValue is null) throw new BusinessException("必填字段必须允许新增填写 {0}", HttpStatusCode.BadRequest, field.Name);
            if (!field.Nullable && !field.Edit && field.DefaultValue is null) throw new BusinessException("无默认值的必填字段必须允许编辑填写 {0}", HttpStatusCode.BadRequest, field.Name);
        }
    }
    /// <summary>
    /// 表及字段描述保持中文且不含标点
    /// </summary>
    /// <param name="value">中文说明</param>
    private void ValidateDescription(string value)
    {
        if (value.Length < 1 || value.Length > configuration.GetValue<int>("CodeGeneration:DescriptionMaxLength") || !Regex.IsMatch(value, "^[\\p{IsCJKUnifiedIdeographs}A-Za-z0-9 ]+$")
            || !Regex.IsMatch(value, "[\\p{IsCJKUnifiedIdeographs}]")) throw new BusinessException("表和字段描述必须包含中文且不含标点 长度须符合配置限制");
    }
    /// <summary>
    /// 数据库名称转换为大驼峰类名
    /// </summary>
    /// <param name="name">数据库名称</param>
    /// <returns>类名称</returns>
    private static string Pascal(string name) => string.Concat(name.Split('_').Select(x => char.ToUpperInvariant(x[0]) + x[1..]));
    /// <summary>
    /// 属性转换为前端字段名
    /// </summary>
    /// <param name="name">数据库名称</param>
    /// <returns>小驼峰名称</returns>
    private static string Camel(string name) { var value = Pascal(name); return char.ToLowerInvariant(value[0]) + value[1..]; }
    /// <summary>
    /// 表名对应固定路由名称
    /// </summary>
    /// <param name="name">表名称</param>
    /// <returns>资源名称</returns>
    private static string Resource(string name) => name.Replace('_', '-');
    /// <summary>
    /// 安全生成字符串常量
    /// </summary>
    /// <param name="value">文本</param>
    /// <returns>转义文本</returns>
    private static string Quote(string value) => JsonSerializer.Serialize(value, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    /// <summary>
    /// 构建实体和公开模型文件
    /// </summary>
    /// <param name="table">表名称</param>
    /// <param name="description">中文说明</param>
    /// <param name="fields">业务字段</param>
    /// <param name="detail">是否明细表</param>
    /// <param name="business">是否组织业务表</param>
    /// <param name="indexes">联合索引字段</param>
    /// <param name="domainName">一级菜单对应业务域</param>
    /// <param name="child">明细模型名称</param>
    /// <returns>源码文件</returns>
    private static IEnumerable<GeneratedFile> Models(string table, string description, List<GeneratorField> fields, bool detail, bool business, List<string> indexes, string domainName, string? child = null)
    {
        var name = Pascal(table);
        // 编码按组织唯一 主子表只保存关联标识 不生成数据库外键
        var codeIndex = fields.Any(f => f.Name == "code")
            ? $"[SugarIndex(\"ux_{table}_code\", {(business ? "nameof(OrganizationId), OrderByType.Asc, " : "")}nameof(Code), OrderByType.Asc, true)]" : "";
        var customIndex = indexes.Count == 0 ? "" : $"[SugarIndex(\"ix_{table}_custom\", new string[] {{ {string.Join(", ", indexes.Select(field => "nameof(" + Pascal(field) + ")"))} }}, new OrderByType[] {{ {string.Join(", ", indexes.Select(_ => "OrderByType.Asc"))} }})]";
        var entityFields = string.Join("\n", fields.Select(f => $$"""
            /// <summary>
            /// {{f.Description}}
            /// </summary>
            [SugarColumn(ColumnName = {{Quote(f.Name)}}, ColumnDescription = {{Quote(f.Description)}}, ColumnDataType = {{Quote(f.Name == "code" ? "varchar(100)" : Types[f.Type].Db)}}, IsNullable = {{f.Nullable.ToString().ToLowerInvariant()}}{{(f.DefaultValue is not null ? ", DefaultValue = " + Quote(SqlDefault(f)) : "")}})]
            public {{Types[f.Type].Cs}}{{(f.Nullable ? "?" : "")}} {{Pascal(f.Name)}} { get; set; }{{Initializer(f)}}
        """));
        var dtoFields = string.Join("\n", fields.Select(f => $$"""
            /// <summary>
            /// {{f.Description}}
            /// </summary>
            {{(f.ReferenceResource.Length > 0 ? "[CodeReference(" + Quote(f.ReferenceResource) + ")]" : "")}}
            [GeneratedWrite({{f.Create.ToString().ToLowerInvariant()}}, {{f.Edit.ToString().ToLowerInvariant()}})]
            public {{Types[f.Type].Cs}}{{(f.Nullable ? "?" : "")}} {{Pascal(f.Name)}} { get; set; }{{Initializer(f)}}
        """));
        var masterProperty = "    /// <summary>\n    /// 主表标识\n    /// </summary>\n    [SugarColumn(ColumnDescription = \"主表标识\")]\n    public long MasterId { get; set; }\n";
        var detailsProperty = child is null ? "" : $$"""
            /// <summary>
            /// 明细集合
            /// </summary>
            public List<{{child}}Dto> Details { get; set; } = [];
        """;
        yield return new($"api/Domains/{domainName}/Entities/{name}.cs", $$"""
        // 生成业务模块 {{description}}数据库实体
        using SqlSugar;
        using API.Common.Entities;
        using API.Tools.Common;
        namespace API.Domains.{{domainName}}.Entities;
        /// <summary>
        /// {{description}}
        /// </summary>
        {{(business ? "" : "[SharedConfiguration]")}}
        [SugarTable({{Quote(table)}}, TableDescription = {{Quote(description)}})]
        {{codeIndex}}
        {{customIndex}}
        public sealed class {{name}} : BaseEntity{{(detail ? ", IDetailEntity" : "")}}
        {
        {{entityFields}}
        {{(detail ? masterProperty : "")}}
        }
        """);
        yield return new($"api/Domains/{domainName}/Dtos/{name}Dto.cs", $$"""
        // 生成业务模块 {{description}}公开字段与写入范围
        using API.Common.Dtos;
        using API.Domains.{{domainName}}.Entities;
        using API.Tools.Common;
        namespace API.Domains.{{domainName}}.Dtos;
        /// <summary>
        /// {{description}}入参与出参
        /// </summary>
        [GeneratedEntity(typeof({{name}}))]
        public sealed class {{name}}Dto : BaseDto{{(child is null ? "" : $", IMasterDto<{child}Dto>")}}
        {
        {{dtoFields}}
        {{detailsProperty}}
        }
        """);
        var rules = string.Join("\n", fields.Where(f => !f.Nullable).Select(f => f.Type == "NAME"
            ? $"        RuleFor(x => x.{Pascal(f.Name)}).NotEmpty().WithMessage(_ => ApiMessages.Text(\"{0}不能为空\", [System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == \"en\" ? {Quote(f.EnglishName.Length > 0 ? f.EnglishName : f.Name)} : {Quote(f.Description)}])){(f.Name == "code" ? ".MaximumLength(options.CodeMaxLength).WithMessage(\"编码长度超过配置限制\")" : "")};"
            : ""));
        yield return new($"api/Domains/{domainName}/Services/{name}Validator.cs", $$"""
        // 生成业务模块 {{description}}字段校验
        using API.Tools.Common;
        using API.Domains.{{domainName}}.Dtos;
        using FluentValidation;
        namespace API.Domains.{{domainName}}.Services;
        /// <summary>
        /// {{description}}字段验证器
        /// </summary>
        public sealed class {{name}}Validator : AbstractValidator<{{name}}Dto>
        {
            /// <summary>
            /// 定义必填字段规则
            /// </summary>
            /// <param name="options">统一字段校验配置</param>
            public {{name}}Validator(ValidationOptions options)
            {
        {{rules}}
            }
        }
        """);
    }
    /// <summary>
    /// 生成模块配置 使用现有列表和编辑组件 不复制公共页面逻辑
    /// </summary>
    /// <param name="input">表定义</param>
    /// <param name="domainName">一级菜单对应业务域</param>
    /// <param name="groupName">一级菜单名称</param>
    /// <returns>源码集合</returns>
    private static List<GeneratedFile> Build(GeneratorInput input, string domainName, string groupName)
    {
        var name = Pascal(input.TableName);
        var resource = Resource(input.TableName);
        var routePath = DomainPath(domainName) + "/" + resource;
        var sourcePath = string.Join("/", routePath.Split('/').Select(segment => char.ToUpperInvariant(segment[0]) + segment[1..]));
        var backendPath = "api/Domains/" + sourcePath;
        var child = input.DetailTableName.Length > 0 ? Pascal(input.DetailTableName) : null;
        var files = Models(input.TableName, input.Description, input.Fields, false, input.IsBusinessTable, input.IndexFields, domainName, child).ToList();
        if (child is not null) files.AddRange(Models(input.DetailTableName, input.DetailDescription, input.DetailFields, true, input.IsBusinessTable, input.DetailIndexFields, domainName));
        var serviceBase = child is null ? $"BaseService<{name}, {name}Dto>" : $"MasterDetailService<{name}, {name}Dto, {child}, {child}Dto>";
        files.Add(new($"api/Domains/{domainName}/Services/{name}Service.cs", $$"""
        // 生成业务模块 {{input.Description}}业务规则
        using API.Authentication.Services;
        using API.Common.Services;
        using API.Common.Repositories;
        using API.Domains.{{domainName}}.Dtos;
        using API.Domains.{{domainName}}.Entities;
        using API.Domains.{{domainName}}.Repositories;
        using FluentValidation;
        namespace API.Domains.{{domainName}}.Services;
        /// <summary>
        /// {{input.Description}}业务服务
        /// </summary>
        /// <param name="repository">模块仓储</param>
        /// <param name="validator">字段验证器</param>
        /// <param name="current">当前登录者</param>
        /// <param name="unit">事务边界</param>
        /// <param name="references">关联编码名称查询</param>
        {{(child is null ? "" : "/// <param name=\"details\">明细仓储</param>\n/// <param name=\"detailValidator\">明细验证器</param>")}}
        public sealed class {{name}}Service({{name}}Repository repository, IValidator<{{name}}Dto> validator,
            CurrentUser current, DatabaseUnitOfWork unit, DorpService references{{(child is null ? "" : $", IRepository<{child}> details, IValidator<{child}Dto> detailValidator")}})
            : {{serviceBase}}(repository.Store, validator, current, unit{{(child is null ? ", references" : ", details, detailValidator, references")}});
        """));
        files.Add(new($"api/Domains/{domainName}/Repositories/{name}Repository.cs", $$"""
        // 生成业务模块 {{input.Description}}持久化边界
        using API.Common.Repositories;
        using API.Domains.{{domainName}}.Entities;
        namespace API.Domains.{{domainName}}.Repositories;
        /// <summary>
        /// {{input.Description}}仓储 复用组织过滤与软删除
        /// </summary>
        /// <param name="store">公共仓储</param>
        public sealed class {{name}}Repository(IRepository<{{name}}> store)
        {
            /// <summary>
            /// 本模块数据访问
            /// </summary>
            public IRepository<{{name}}> Store { get; } = store;
        }
        """));
        files.Add(new($"api/Domains/{domainName}/Controllers/{name}Controller.cs", $$"""
        // 生成业务模块 {{input.Description}}接口
        using API.Common.Controllers;
        using API.Domains.{{domainName}}.Dtos;
        using API.Infrastructure;
        using API.Tools.Common;
        using API.Domains.{{domainName}}.Services;
        using Microsoft.AspNetCore.Mvc;
        namespace API.Domains.{{domainName}}.Controllers;
        /// <summary>
        /// {{input.Description}}管理接口
        /// </summary>
        /// <param name="service">模块业务服务</param>
        [Route("api/{{routePath}}")]
        [ResourcePermission("{{resource}}")]
        public sealed class {{name}}Controller({{name}}Service service) : BaseController<{{name}}Dto>(service)
        {
        {{(child is null ? "" : $$"""
            /// <summary>
            /// 子表查询字段 沿用主表读取权限
            /// </summary>
            /// <returns>明细字段元数据</returns>
            [HttpGet("details/fields")]
            [ResourceAction("read")]
            public ApiResponse<FieldDefinition[]> DetailFields() => ApiResponse<FieldDefinition[]>.Create(HttpContext, service.DetailFields());
            /// <summary>
            /// 查询当前主表明细 支持公共字段过滤及分页
            /// </summary>
            /// <param name="id">主表标识</param>
            /// <param name="input">分页查询条件</param>
            /// <returns>明细分页</returns>
            [HttpGet("{id:long}/details")]
            [ResourceAction("read")]
            public async Task<ApiResponse<PageResponse<{{child}}Dto>>> DetailPageAsync(long id, [FromQuery] PageQuery input)
                => ApiResponse<PageResponse<{{child}}Dto>>.Create(HttpContext, await service.DetailPageAsync(id, input));
        """)}}
        }
        """));
        object Field(GeneratorField f) => new { key = Camel(f.Name), label = f.Description, type = f.ReferenceResource.Length > 0 ? "dorp" : Types[f.Type].Ui, dorp = f.ReferenceResource.Length > 0 ? f.ReferenceResource : null, @default = DefaultConstant(f),
            maxLength = f.Name == "code" ? (int?)100 : null, required = !f.Nullable, createOnly = f.Create && !f.Edit, editOnly = !f.Create && f.Edit };
        object Column(GeneratorField f) => new { key = Camel(f.Name), label = f.Description, format = f.Type == "DATE" ? "date" : f.Type == "BOOL" ? "status" : null };
        var module = new { resource, title = MaintenanceTitle(input.Description), description = input.Remark, group = groupName, importable = child is null,
            fields = input.Fields.Where(f => f.Create || f.Edit).Select(Field), columns = input.Fields.Select(Column),
            queryFields = input.Fields.Where(f => f.Query).Select(f => new { key = Camel(f.Name), type = Types[f.Type].Query, dorp = f.ReferenceResource.Length > 0 ? f.ReferenceResource : null }),
            detail = child is null ? null : new { resource = Resource(input.DetailTableName), foreignKey = "masterId",
                fields = input.DetailFields.Where(f => f.Create || f.Edit).Select(Field), columns = input.DetailFields.Select(Column),
                queryFields = input.DetailFields.Where(f => f.Query).Select(f => new { key = Camel(f.Name), type = Types[f.Type].Query, dorp = f.ReferenceResource.Length > 0 ? f.ReferenceResource : null }) } };
        var json = JsonSerializer.Serialize(module, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        files.Add(new($"web/src/views/{sourcePath}/index.vue", $$"""
        <!-- 页面路由 /{{routePath}} 后端目录 {{backendPath}} 实体 {{name}} DTO {{name}}Dto 数据表 {{input.TableName}}{{(child is null ? "" : " " + input.DetailTableName)}} -->
        <script setup lang="ts">
        import type { Module } from '@/components/Common/Resource/resource'
        import ResourceList from '@/components/Common/Resource/ResourceList.vue'
        import { useResourceList } from '@/components/Common/Resource/useResourceList'
        const module = {{json}} as unknown as Module
        const state = useResourceList(module)
        </script>
        <template><ResourceList :state="state" /></template>
        """));
        // 仅保存路由注册所需元数据，业务字段与查询配置保留在 Vue 页面中。
        files.Add(new($"web/src/views/{sourcePath}/index.route.json", JsonSerializer.Serialize(new { resource, title = MaintenanceTitle(input.Description),
            group = groupName, path = "/" + routePath, page = $"{sourcePath}/index.vue" }, new JsonSerializerOptions { WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })));
        var translations = input.Fields.Concat(input.DetailFields).Where(f => f.EnglishName.Length > 0).GroupBy(f => f.Description).ToDictionary(g => g.Key, g => g.First().EnglishName);
        if (input.EnglishName.Length > 0)
        {
            translations[input.Description] = input.EnglishName;
            translations[MaintenanceTitle(input.Description)] = input.EnglishName + " maintenance";
        }
        files.Add(new($"web/src/views/{sourcePath}/index.locale.json", JsonSerializer.Serialize(translations, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })));
        files.Add(new($"api/Tools/GeneratedDefinitions/{resource}.json", JsonSerializer.Serialize(input, new JsonSerializerOptions { WriteIndented = true })));
        // 主子表属于同一功能 DTO 集中在主功能文件中
        if (child is not null)
        {
            var detailDto = files.Single(file => file.Path == $"api/Domains/{domainName}/Dtos/{child}Dto.cs");
            var masterIndex = files.FindIndex(file => file.Path == $"api/Domains/{domainName}/Dtos/{name}Dto.cs");
            var namespaceEnd = detailDto.Content.IndexOf(';', detailDto.Content.IndexOf("namespace ", StringComparison.Ordinal));
            files[masterIndex] = files[masterIndex] with { Content = files[masterIndex].Content + "\n\n" + detailDto.Content[(namespaceEnd + 1)..].TrimStart() };
            files.Remove(detailDto);
        }
        // 页面路由作为主要源码的检索入口 真实表名保留在实体映射中
        var sourceHeader = $"// 页面路由 /{routePath}\n// 数据表 {input.TableName}{(child is null ? "" : " " + input.DetailTableName)}\n// 实体 {name}{(child is null ? "" : " " + child)} DTO {name}Dto{(child is null ? "" : " " + child + "Dto")}\n";
        var domainPrefix = $"api/Domains/{domainName}/";
        return files.Select(file => file.Path.StartsWith(domainPrefix, StringComparison.Ordinal)
            ? file with { Path = backendPath + "/" + file.Path[domainPrefix.Length..], Content = sourceHeader + file.Content.Replace("API.Domains." + domainName + ".", "API.Domains." + domainName + "." + name + ".", StringComparison.Ordinal) }
            : file).ToList();
    }
}
