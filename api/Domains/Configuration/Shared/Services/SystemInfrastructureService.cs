// 页面路由 /configuration/system-config
// 页面路由 /configuration/dictionary
using API.Authentication.Services;
using API.Common.Repositories;
using API.Common.Services;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Dtos;
using API.Domains.Configuration.Repositories;
using API.Domains.Logs.Entities;
using API.Tools.Common;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace API.Domains.Configuration.Services;

/// <summary>
/// 组织配置 字典 流水号以及显式业务审计
/// </summary>
/// <param name="repository">组织数据访问仓储</param>
/// <param name="current">当前认证用户</param>
/// <param name="http">当前 HTTP 请求访问器</param>
/// <param name="unit">组织事务边界</param>
/// <param name="revisions">运行资源版本</param>
/// <param name="personalDictionaries">个人字典服务。</param>
/// <param name="personalReader">个人资源读取服务。</param>
/// <param name="reads">组织业务读取缓存。</param>
/// <param name="organization">当前组织上下文。</param>
public sealed partial class SystemInfrastructureService(InfrastructureRepository repository, CurrentUser current, IHttpContextAccessor http, DatabaseUnitOfWork unit, RuntimeSettingsRepository revisions, API.Domains.Personal.Repositories.PersonalDictionaryRepository personalDictionaries, API.Domains.Personal.Services.PersonalReadService personalReader, API.Infrastructure.ReadCache reads, OrganizationContext organization)
{
    // 同一组织的参数与字典写入串行化 防止删除类型与新增条目竞争 审计同事务提交
    /// <summary>
    /// 在组织配置事务锁下执行写入 保持配置与审计一致
    /// </summary>
    /// <param name="action">当前事务内执行的配置写入</param>
    /// <returns>写入完成任务</returns>
    private async Task WriteAsync(Func<Task> action) => await unit.ExecuteAsync(async () =>
    {
        await action();
        return true;
    }, "infrastructure-data:" + current.OrganizationId);
    /// <summary>
    /// 校验配置 字典或序列编码格式 拒绝空值与非法字符
    /// </summary>
    /// <param name="value">待保存的值</param>
    /// <returns>处理后的字符串</returns>
    public static string Code(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 100 ||
            !Regex.IsMatch(value, "^[a-zA-Z0-9_:-]+$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
            throw new BusinessException("编码仅允许字母、数字、下划线、冒号和短横线，最多 100 字符");
        return value;
    }

    /// <summary>
    /// 读取当前组织系统配置列表
    /// </summary>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public Task<List<SystemConfig>> ConfigsAsync() => repository.ConfigsAsync();
    /// <summary>
    /// 列出当前组织字典类型
    /// </summary>
    public async Task<List<string>> DictionaryTypesAsync() => (await DictionaryDefinitionsAsync()).Select(x=>x.Code).ToList();
    /// <summary>
    /// 类型名称与用途 供字典维护使用
    /// </summary>
    public async Task<List<DictionaryDefinitionDto>> DictionaryDefinitionsAsync()
    {
        var version = await repository.DictionaryVersionAsync(false);
        var platformVersion = await repository.DictionaryVersionAsync(true);
        return await reads.GetAsync($"dictionary-definitions:{organization.DatabaseName}:{organization.RequiredId}",
            new { version, platformVersion }, TimeSpan.FromMinutes(10), async () =>
                (await repository.DictionaryDefinitionsAsync()).Where(x => x.Code != "note_label" && !InfrastructureRepository.IsPlatformDictionary(x.Code))
                    .Concat(await repository.PlatformDefinitionsAsync())
                    .Select(x => new DictionaryDefinitionDto(x.Code, x.Name, x.Remark, x.Category, x.Enabled, x.IsSystem)).ToList());
    }
    /// <summary>
    /// 保存类型中文名称及业务用途
    /// </summary>
    /// <param name="code">连接配置编码</param>
    /// <param name="remark">备注</param>
    /// <param name="name">类型显示名称</param>
    /// <param name="enabled">是否启用此类型</param>
    /// <param name="category">所属业务菜单或公共分类</param>
    public Task SaveDictionaryDefinitionAsync(string code, string name, string remark, bool enabled, string category = "公共") => InfrastructureRepository.IsPlatformDictionary(code) ? SavePlatformDefinitionAsync(code, name, remark, enabled, category) : WriteAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || remark.Length > 1000) throw new BusinessException("类型名称或说明长度无效");
        if (string.IsNullOrWhiteSpace(category) || category.Length > 100) throw new BusinessException("请选择有效的字典分类");
        await repository.SaveDictionaryDefinitionAsync(new DictionaryType { Code = Code(code), Name = name, Remark = remark, Category = category.Trim(),
            Enabled = enabled, OrganizationId = current.OrganizationId, CreatedByUserId = current.Id });
        await AuditAsync("dictionary:type-save", code);
    });
    /// <summary>
    /// 仅允许删除空字典类型
    /// </summary>
    /// <param name="code">连接配置编码</param>
    public Task DeleteDictionaryDefinitionAsync(string code) => InfrastructureRepository.IsPlatformDictionary(code) ? DeletePlatformDictionaryAsync(code,null) : WriteAsync(async () =>
    {
        if (await repository.DictionaryDefinitionAsync(code) is { IsSystem: true }) throw new BusinessException("系统字典由代码维护 不能删除");
        if (code == BuiltInDictionaryType.NotificationCategory.Code()) throw new BusinessException("通知类别已被通知功能使用，不能删除类型");
        if (await repository.DeleteDictionaryDefinitionAsync(Code(code), current.Id) == 0) throw new BusinessException("请先删除该类型下的字典项，或确认类型仍然存在");
        await AuditAsync("dictionary:type-delete", code);
    });
    /// <summary>
    /// 业务表单只读取启用类型中的启用选项
    /// </summary>
    /// <param name="type">字典类型</param>
    /// <param name="input">搜索及分页</param>
    /// <returns>必要选项字段</returns>
    public async Task<DorpOption[]> DictionaryOptionsAsync(string type, DorpQuery? input = null)
    {
        input ??= new DorpQuery();
        new PageQuery { Page = input.Page, PageSize = input.PageSize }.EnsureValid();
        if (input.PageSize > 200 || input.Ids is null || input.Ids.Length > Math.Min(200, current.Options.MaxFilterValues) || input.Ids.Any(x => x <= 0))
            throw new BusinessException("下拉查询内容过长或无效");
        input.PageSize = Math.Min(input.PageSize, current.Options.MaxPageSize);
        if (type == "note_label")
        {
            await current.RequireAsync("notes:read"); await personalReader.SelectAsync("notes");
            return await personalDictionaries.OptionsAsync(type, personalReader.UserId, input);
        }
        if (type.StartsWith("couple_", StringComparison.Ordinal) || type.StartsWith("personal_", StringComparison.Ordinal))
        {
            await API.Domains.Personal.Services.PersonalDictionaryService.RequireOptionsAsync(current,type);
            return await personalDictionaries.OptionsAsync(Code(type), current.Id, input);
        }
        type = Code(type);
        if ((input.Keyword?.Length ?? 0) > 100 || (input.Code?.Length ?? 0) > 100)
            throw new BusinessException("下拉查询内容过长或无效");
        var version = await repository.DictionaryVersionAsync(InfrastructureRepository.IsPlatformDictionary(type));
        return await reads.GetAsync($"dictionary-options:{organization.DatabaseName}:{organization.RequiredId}",
            new { type, version, input.Page, input.PageSize, input.Keyword, input.Code, Ids = input.Ids.Order().ToArray() },
            TimeSpan.FromMinutes(10), () => repository.DictionaryOptionsAsync(type, input));
    }
    /// <summary>
    /// 仅暴露已接入界面的非敏感配置 不返回任意自定义参数
    /// </summary>
    public async Task<object> AppearanceAsync()
    {
        var values = await repository.AppearanceAsync();
        var systemName = values.GetValueOrDefault("ui:system-name");
        var welcomeMessage = values.GetValueOrDefault("ui:welcome-message");
        var popup = values.GetValueOrDefault("notifications:popup-enabled");
        return new { SystemName = string.IsNullOrWhiteSpace(systemName) ? "Frame" : systemName,
            WelcomeMessage = welcomeMessage ?? "欢迎使用管理工作台", NotificationPopupEnabled = popup != "false",
            Settings = API.Authentication.Dtos.FrameworkSettingsDto.From(current.Options) };
    }
    /// <summary>
    /// 软删除配置并记录业务审计
    /// </summary>
    /// <param name="code">连接配置编码</param>
    public Task DeleteConfigAsync(string code) => WriteAsync(async () =>
    {
        if (code.StartsWith("runtime:", StringComparison.Ordinal)) throw new BusinessException("运行参数请在实时参数页面维护");
        if (InfrastructureDataDefaults.ConfigCodes.Contains(code)) throw new BusinessException("内置界面参数不能删除，可修改其配置值");
        await repository.DeleteConfigAsync(Code(code), current.Id);
        await revisions.TouchAsync(current.Id);
        await AuditAsync("config:delete", code);
    });
    /// <summary>
    /// 按校验后的编码读取组织配置
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public Task<SystemConfig?> ConfigAsync(string code) => repository.ConfigAsync(Code(code));
    /// <summary>
    /// 维护组织配置及审计字段 保存后记录业务审计
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <param name="name">名称</param>
    /// <param name="value">待保存的值</param>
    /// <returns>异步操作完成任务</returns>
    /// <param name="remark">备注</param>
    public Task SaveConfigAsync(string code, string name, string value, string remark = "") => WriteAsync(async () =>
    {
        if (code.StartsWith("runtime:", StringComparison.Ordinal)) throw new BusinessException("运行参数请在实时参数页面维护");
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || value.Length > 16000) throw new BusinessException("配置名称或值长度无效");
        if (remark.Length > 1000) throw new BusinessException("用途说明最多 1000 字符");
        if (code == "ui:system-name" && (string.IsNullOrWhiteSpace(value) || value.Length > 40)) throw new BusinessException("系统名称必须为 1 至 40 字符");
        if (code == "ui:welcome-message" && value.Length > 200) throw new BusinessException("工作台欢迎语最多 200 字符");
        if (code == "notifications:popup-enabled" && value is not ("true" or "false")) throw new BusinessException("通知弹窗提醒只能设置为 true 或 false");
        await repository.SaveConfigAsync(new SystemConfig { Code = Code(code), Name = name, Value = value, Remark = remark,
            OrganizationId = current.OrganizationId, CreatedByUserId = current.Id });
        await revisions.TouchAsync(current.Id);
        await AuditAsync("config:save", code);
    });
    /// <summary>
    /// 读取指定字典类型 可按权限包含停用项
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="includeDisabled">是否包含停用条目</param>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public async Task<List<DictionaryItemDto>> DictionaryAsync(string type, bool includeDisabled = false)
    {
        type = Code(type);
        var version = await repository.DictionaryVersionAsync(InfrastructureRepository.IsPlatformDictionary(type));
        return await reads.GetAsync($"dictionary-items:{organization.DatabaseName}:{organization.RequiredId}",
            new { type, includeDisabled, version }, TimeSpan.FromMinutes(10), async () => (await repository.DictionaryAsync(type, includeDisabled))
                .Select(x => new DictionaryItemDto(x.Type, x.Code, x.Name, x.Sort, x.Enabled, x.Remark, x.IsSystem)).ToList());
    }
    /// <summary>
    /// 按类型与编码保存组织字典条目
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="code">组织内业务编码</param>
    /// <param name="name">名称</param>
    /// <param name="sort">排序值</param>
    /// <param name="enabled">是否启用</param>
    /// <returns>异步操作完成任务</returns>
    /// <param name="remark">备注</param>
    public Task SaveDictionaryAsync(string type, string code, string name, int sort, bool enabled, string remark = "") => InfrastructureRepository.IsPlatformDictionary(type) ? SavePlatformItemAsync(type, code, name, sort, enabled, remark) : WriteAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new BusinessException("字典名称长度必须为 1 至 100");
        if (remark.Length > 1000) throw new BusinessException("用途说明最多 1000 字符");
        if (await repository.DictionaryDefinitionAsync(Code(type)) is null)
            await SaveDictionaryDefinitionAsync(type, type, "", true);
        var itemCode = (await repository.DictionaryAsync(type, true)).Any(x => x.Code == code && x.IsSystem) ? code : Code(code);
        await repository.SaveDictionaryAsync(new DictionaryItem { Type = Code(type), Code = itemCode, Name = name, Sort = sort, Remark = remark,
            Enabled = enabled, OrganizationId = current.OrganizationId, CreatedByUserId = current.Id });
        await AuditAsync("dictionary:save", type + ":" + code);
    });
    /// <summary>
    /// 软删除指定字典条目并记录操作审计
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="code">组织内业务编码</param>
    /// <returns>异步操作完成任务</returns>
    public Task DeleteDictionaryAsync(string type, string code) => InfrastructureRepository.IsPlatformDictionary(type) ? DeletePlatformDictionaryAsync(type,code) : WriteAsync(async () =>
    {
        if ((await repository.DictionaryAsync(type, true)).Any(x => x.Code == code && x.IsSystem)) throw new BusinessException("系统字典条目不能删除");
        await repository.DeleteDictionaryAsync(Code(type), Code(code), current.Id);
        await AuditAsync("dictionary:delete", type + ":" + code);
    });
    /// <summary>
    /// 获取当前组织序列下一个值 由数据库保证原子递增
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public Task<long> NextAsync(string code) => unit.ExecuteAsync(() => repository.NextAsync(Code(code), current.Id),
        "sequence:" + current.OrganizationId + ":" + Code(code));
    /// <summary>
    /// 记录当前操作账号 客户端地址及链路关联信息
    /// </summary>
    /// <param name="action">审计操作编码</param>
    /// <param name="target">被操作的业务对象</param>
    /// <returns>异步操作完成任务</returns>
    public Task AuditAsync(string action, string target)
    {
        if (string.IsNullOrWhiteSpace(action) || action.Length > 100 || target.Length > 200) throw new BusinessException("审计动作或目标长度无效");
        var userName = http.HttpContext?.User.Identity?.Name ?? "";
        return repository.InsertAuditAsync(new BusinessAuditLog { Action = action, Target = target,
            Module = action.Split(':')[0], UserName = userName[..Math.Min(100, userName.Length)],
            ClientIp = API.Infrastructure.RequestClient.Ip(http.HttpContext),
            OrganizationId = current.OrganizationId, CreatedByUserId = current.Id, TraceId = Activity.Current?.Id ?? "" });
    }
}
