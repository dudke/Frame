using API.Authentication.Services;
using API.Common.Entities;
using API.Common.Repositories;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using System.Reflection;
using SqlSugar;
using API.Tools.Common;
using API.Domains.Configuration.Services;
namespace API.Common.Services;

/// <summary>
/// 全部下拉资源在此集中注册 编码及名称属性由开发者指定
/// </summary>
/// <param name="repository">下拉公共仓储</param>
/// <param name="current">当前登录者</param>
/// <param name="dictionaries">业务字典选项</param>
/// <param name="accounting">本人记账选项仓储</param>
/// <param name="notes">便签本业务选项</param>
/// <param name="reader">个人空间读取对象</param>
/// <param name="personalAccess">当前组织成员选项</param>
/// <param name="personalDictionaries">个人字典服务。</param>
public sealed class DorpService(DorpRepository repository, CurrentUser current, SystemInfrastructureService dictionaries, API.Domains.Personal.Repositories.AccountingRepository accounting,
    API.Domains.Personal.Repositories.NotesRepository notes, API.Domains.Personal.Services.PersonalReadService reader,
    API.Domains.Personal.Repositories.PersonalViewerRepository personalAccess, API.Domains.Personal.Repositories.PersonalDictionaryRepository personalDictionaries)
{
    /// <summary>
    /// 一次获取多个已注册来源 每个来源仍独立校验权限并限制分页
    /// </summary>
    /// <param name="resources">来源键 字典使用 dictionary:类型</param>
    /// <param name="input">各来源共用搜索及分页</param>
    /// <returns>按调用键索引的选项</returns>
    public async Task<Dictionary<string, DorpOption[]>> BatchAsync(string[] resources, DorpQuery input)
    {
        if (resources is null || resources.Length is < 1 or > 16 || resources.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 120)
            || resources.Distinct(StringComparer.Ordinal).Count() != resources.Length) throw new BusinessException("下拉来源无效或超过十六项");
        var result = new Dictionary<string, DorpOption[]>();
        // 请求级 SqlSugar 客户端顺序执行 避免同连接并发使用
        foreach (var key in resources) result[key] = await ListAsync(key, input);
        return result;
    }
    #region 枚举下拉
    /// <summary>
    /// 已注册枚举转换为统一下拉选项 保留数值编码 支持搜索和回显
    /// </summary>
    /// <typeparam name="TEnum">由控制器明确注册的枚举</typeparam>
    /// <param name="input">搜索及回显条件</param>
    /// <returns>全部匹配的枚举选项</returns>
    public DorpOption[] EnumList<TEnum>(DorpQuery input) where TEnum : struct, Enum
    {
        var keyword = input.Keyword?.Trim() ?? "";
        if (keyword.Length > current.Options.MaxFilterLength || (input.Code?.Length ?? 0) > current.Options.MaxFilterLength)
            throw new BusinessException("下拉查询内容过长或无效");
        var options = Enum.GetValues<TEnum>().Distinct().Select(value =>
        {
            var code = Convert.ToInt64(value).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var name = typeof(TEnum).GetField(value.ToString())?.GetCustomAttribute<System.ComponentModel.DescriptionAttribute>()?.Description;
            return new DorpOption(0, code, name ?? code + " " + value);
        }).Where(option => (string.IsNullOrEmpty(input.Code) || option.Code == input.Code)
            && (keyword.Length == 0 || option.Code.Contains(keyword, StringComparison.OrdinalIgnoreCase) || option.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase))).ToArray();
        Validate(input);
        return options.Skip((input.Page - 1) * input.PageSize).Take(input.PageSize).ToArray();
    }
    #endregion

    /// <summary>
    /// 校验资源权限并读取下拉选项 新业务表在此添加注册分支
    /// </summary>
    /// <param name="resource">下拉资源编码</param>
    /// <param name="input">查询条件</param>
    /// <returns>名称与编码选项</returns>
    public async Task<DorpOption[]> ListAsync(string resource, DorpQuery input)
    {
        Validate(input);
        resource = resource switch { "user" => "users", "menu" => "menus", "role" => "roles", "department" => "departments", "position" => "positions", "organization" => "organizations", _ => resource };
        if (resource is "personal-note-users" or "personal-accounting-users" or "personal-game-users")
        {
            var module = resource == "personal-note-users" ? "notes" : resource == "personal-game-users" ? "games-records" : "accounting";
            if (input.Consumer != module || input.Action != "read") throw new BusinessException("不支持此业务选项动作");
            await current.RequireAsync(module + ":view-others");
            return await personalAccess.MembersAsync(input);
        }
        if (resource.StartsWith("accounting-", StringComparison.Ordinal)) await reader.SelectAsync("accounting");
        if (resource == "note-notebooks" || resource == "dictionary:note_label" && input.Consumer == "notes") await reader.SelectAsync("notes");
        if (resource == "note-notebooks")
        {
            if (input.Consumer != "notes" || input.Action is not ("read" or "create" or "update" or "move")) throw new BusinessException("不支持此业务选项动作");
            await current.RequireAsync("notes:" + input.Action);
            return await notes.NotebookDorpAsync(input);
        }
        if (resource is "accounting-category-roots-expense" or "accounting-category-roots-income")
        {
            if (input.Consumer is not (null or "" or "accounting-categories") || input.Action is not (null or "create" or "update")) throw new BusinessException("不支持此业务选项动作");
            await current.RequireAsync("accounting-categories:" + (input.Action ?? "read"));
            var kind = resource.EndsWith("expense", StringComparison.Ordinal) ? "expense" : "income";
            var keyword = input.Keyword ?? "";
            var roots = await accounting.Owned<API.Domains.Personal.Entities.AccountingCategory>().Where(x => x.Kind == kind && x.ParentId == null)
                .WhereIF(input.Ids.Length > 0, x => input.Ids.Contains(x.Id)).WhereIF(keyword.Length > 0, x => x.Name.Contains(keyword))
                .OrderBy(x => x.CreatedAt).OrderBy(x => x.Id).Select(x => new { x.Id, x.Name }).ToPageListAsync(input.Page, input.PageSize);
            return roots.Select(x => new DorpOption(x.Id, x.Id.ToString(), x.Name)).ToArray();
        }
        if (resource is "accounting-accounts" or "accounting-expense-categories" or "accounting-income-categories")
        {
            if (input.Consumer is not (null or "" or "accounting") || input.Action is not (null or "create" or "update")) throw new BusinessException("不支持此业务选项动作");
            await current.RequireAsync("accounting:" + (input.Action ?? "read"));
            var keyword = input.Keyword ?? "";
            if (resource == "accounting-accounts")
            {
                var query = accounting.Owned<API.Domains.Personal.Entities.PersonalAccount>()
                    .WhereIF(input.Ids.Length > 0, x => input.Ids.Contains(x.Id)).WhereIF(keyword.Length > 0, x => x.Name.Contains(keyword));
                var rows = await query.OrderBy(x => x.Name).Select(x => new { x.Id, x.Name }).ToPageListAsync(input.Page, input.PageSize);
                return rows.Select(x => new DorpOption(x.Id, x.Id.ToString(), x.Name)).ToArray();
            }
            var kind = resource == "accounting-expense-categories" ? "expense" : "income";
            var categories = await accounting.Owned<API.Domains.Personal.Entities.AccountingCategory>().Where(x => x.Kind == kind)
                .WhereIF(input.Ids.Length > 0, x => input.Ids.Contains(x.Id)).WhereIF(keyword.Length > 0, x => x.Name.Contains(keyword))
                .OrderBy(x => x.Name).Select(x => new { x.Id, x.Name }).ToPageListAsync(input.Page, input.PageSize);
            return categories.Select(x => new DorpOption(x.Id, x.Id.ToString(), x.Name)).ToArray();
        }
        if (resource.StartsWith("dictionary:", StringComparison.Ordinal))
        {
            if (resource == "dictionary:note_label")
            {
                if (input.Consumer is not (null or "" or "notes") || input.Action is not (null or "read" or "create" or "update"))
                    throw new BusinessException("不支持此业务选项动作");
                if (input.Consumer == "notes" || !await current.CanAsync("dictionary:read"))
                    await current.RequireAsync("notes:" + (input.Action ?? "read"));
            }
            if (resource == "dictionary:note_label") return await personalDictionaries.OptionsAsync("note_label", reader.UserId, input);
            if (resource.StartsWith("dictionary:couple_", StringComparison.Ordinal) || resource.StartsWith("dictionary:personal_", StringComparison.Ordinal))
            { await API.Domains.Personal.Services.PersonalDictionaryService.RequireOptionsAsync(current,resource[11..]); return await personalDictionaries.OptionsAsync(resource[11..], current.Id, input); }
            return await dictionaries.DictionaryOptionsAsync(resource[11..], input);
        }
        if (resource == "enum-http-status-code") return await dictionaries.DictionaryOptionsAsync("sys_http_status_code", input);
        if (resource == "enum-data-scope") return await dictionaries.DictionaryOptionsAsync("sys_data_scope", input);
        input.Keyword ??= "";
        if (input.Keyword.Length > current.Options.MaxFilterLength || (input.Code?.Length ?? 0) > current.Options.MaxFilterLength)
            throw new BusinessException("下拉查询内容过长或无效");
        // 权限按真实资源校验 新资源不能因为共用接口自动放行
        return resource switch
        {
            "users" => await ReadAsync<User>(resource, input, nameof(User.UserName), nameof(User.DisplayName)),
            "roles" => await ReadAsync<Role>(resource, input, nameof(Role.Code), nameof(Role.Name)),
            "menus" => await ReadAsync<Menu>(resource, input, nameof(Menu.Code), nameof(Menu.Name)),
            "departments" => await ReadAsync<Department>(resource, input, nameof(Department.Code), nameof(Department.Name)),
            "positions" => await ReadAsync<Position>(resource, input, nameof(Position.Code), nameof(Position.Name)),
            "organizations" => await ReadAsync<Organization>(resource, input, nameof(Organization.Code), nameof(Organization.Name)),
            _ => await ReadGeneratedAsync(resource, input)
        };
    }
    /// <summary>
    /// 校验并限制每个来源的查询成本
    /// </summary>
    /// <param name="input">搜索及分页条件</param>
    private void Validate(DorpQuery input)
    {
        new PageQuery { Page = input.Page, PageSize = input.PageSize }.EnsureValid();
        if (input.PageSize > 200 || input.Ids is null || input.Ids.Length > Math.Min(200, current.Options.MaxFilterValues) || input.Ids.Any(x => x <= 0)
            || (input.Keyword?.Length ?? 0) > current.Options.MaxFilterLength
            || (input.Code?.Length ?? 0) > current.Options.MaxFilterLength) throw new BusinessException("下拉查询内容过长或无效");
        input.PageSize = Math.Min(input.PageSize, current.Options.MaxPageSize);
    }
    /// <summary>
    /// 每个注册资源复用权限及组织校验
    /// </summary>
    /// <typeparam name="T">实体类型</typeparam>
    /// <param name="resource">权限前缀</param>
    /// <param name="input">下拉条件</param>
    /// <param name="code">编码属性</param>
    /// <param name="name">名称属性</param>
    /// <returns>完整选项</returns>
    private async Task<DorpOption[]> ReadAsync<T>(string resource, DorpQuery input, string code, string name) where T : BaseEntity, new()
    {
        if (!string.IsNullOrEmpty(input.Consumer)) await RequireConsumerAsync(resource, input);
        else if (!await current.CanAsync(resource + ":dorp")) await current.RequireAsync(resource + ":read");
        return await repository.ListAsync<T>(input, current.OrganizationId, code, name);
    }
    /// <summary>
    /// 业务表单只获得声明过的引用选项 不因此取得来源模块读取权限
    /// </summary>
    /// <param name="resource">选项来源</param>
    /// <param name="input">消费业务与动作</param>
    /// <returns>授权检查任务</returns>
    private async Task RequireConsumerAsync(string resource, DorpQuery input)
    {
        if (input.Consumer?.Length > 100 || input.Action is not ("create" or "update")) throw new BusinessException("不支持此业务选项动作");
        var consumer = input.Consumer!;
        await current.RequireAsync(consumer + ":" + input.Action);
        if (consumer == "users" && (resource is "departments" or "positions"))
            return;
        var dto = typeof(User).Assembly.GetTypes().FirstOrDefault(type => type.GetCustomAttribute<GeneratedEntityAttribute>()?.EntityType
            .GetCustomAttribute<SugarTable>()?.TableName.Replace('_', '-') == consumer);
        var models = dto is null ? Array.Empty<Type>() : new[] { dto }.Concat(dto.GetInterfaces()
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IMasterDto<>)).Select(type => type.GetGenericArguments()[0]));
        if (!models.SelectMany(type => type.GetProperties()).Any(property => property.GetCustomAttribute<CodeReferenceAttribute>()?.Resource == resource
            && property.GetCustomAttribute<GeneratedWriteAttribute>() is { } write && (input.Action == "create" ? write.Create : write.Edit)))
            throw new BusinessException("业务未声明此选项来源", HttpStatusCode.Forbidden);
    }
    /// <summary>
    /// 从已编译生成模块解析资源 不接受任意表名
    /// </summary>
    /// <param name="resource">资源编码</param>
    /// <returns>实体与编码名称属性</returns>
    private static (Type Type, string Code, string Name) Source(string resource)
    {
        var builtin = resource switch { "users" => typeof(User), "roles" => typeof(Role), "menus" => typeof(Menu), "departments" => typeof(Department), "positions" => typeof(Position), "organizations" => typeof(Organization), _ => null };
        var type = builtin ?? typeof(User).Assembly.GetTypes().Select(x => x.GetCustomAttribute<GeneratedEntityAttribute>()?.EntityType)
            .FirstOrDefault(x => x?.GetCustomAttribute<SugarTable>()?.TableName.Replace('_', '-') == resource);
        var code = type == typeof(User) ? "UserName" : "Code";
        var name = type == typeof(User) ? "DisplayName" : "Name";
        if (type is null || type.GetProperty(code)?.PropertyType != typeof(string) || type.GetProperty(name)?.PropertyType != typeof(string))
            throw new BusinessException("下拉来源不存在或缺少字符串 code name 字段 {0}", HttpStatusCode.BadRequest, resource);
        return (type, code, name);
    }
    /// <summary>
    /// 生成模块自动复用下拉查询
    /// </summary>
    /// <param name="resource">资源编码</param>
    /// <param name="input">查询条件</param>
    /// <returns>名称与编码</returns>
    private Task<DorpOption[]> ReadGeneratedAsync(string resource, DorpQuery input)
    {
        var source = Source(resource);
        return (Task<DorpOption[]>)GetType().GetMethod(nameof(ReadAsync), BindingFlags.NonPublic | BindingFlags.Instance)!
            .MakeGenericMethod(source.Type).Invoke(this, [resource, input, source.Code, source.Name])!;
    }
    /// <summary>
    /// 导出关联编码时按来源权限批量读取名称
    /// </summary>
    /// <param name="resource">来源资源</param>
    /// <param name="codes">待转换编码</param>
    /// <returns>编码名称字典</returns>
    public async Task<Dictionary<string, string>> NamesAsync(string resource, IEnumerable<string> codes)
    {
        if (!await current.CanAsync(resource + ":dorp")) await current.RequireAsync(resource + ":read");
        var source = Source(resource);
        var result = new Dictionary<string, string>();
        foreach (var batch in codes.Where(x => !string.IsNullOrEmpty(x)).Distinct().Chunk(Math.Max(1, Math.Min(current.Options.MaxFilterValues, current.Options.MaxPageSize))))
        {
            var task = (Task<Dictionary<string, string>>)repository.GetType().GetMethod(nameof(DorpRepository.NamesAsync))!
                .MakeGenericMethod(source.Type).Invoke(repository, [batch, current.OrganizationId, source.Code, source.Name])!;
            foreach (var value in await task) result[value.Key] = value.Value;
        }
        return result;
    }

}
