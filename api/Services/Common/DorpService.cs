using API.Entities;
using API.Repositories;
using System.Reflection;
using SqlSugar;
using API.Tools.Common;
namespace API.Services;

/// <summary>
/// 全部下拉资源在此集中注册 编码及名称属性由开发者指定
/// </summary>
/// <param name="repository">下拉公共仓储</param>
/// <param name="current">当前登录者</param>
public sealed class DorpService(DorpRepository repository, CurrentUser current)
{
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
        return options;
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
        if (!await current.CanAsync(resource + ":dorp")) await current.RequireAsync(resource + ":read");
        return await repository.ListAsync<T>(input, current.OrganizationId, code, name);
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
        foreach (var batch in codes.Where(x => !string.IsNullOrEmpty(x)).Distinct().Chunk(Math.Max(1, current.Options.MaxFilterValues)))
        {
            var task = (Task<Dictionary<string, string>>)repository.GetType().GetMethod(nameof(DorpRepository.NamesAsync))!
                .MakeGenericMethod(source.Type).Invoke(repository, [batch, current.OrganizationId, source.Code, source.Name])!;
            foreach (var value in await task) result[value.Key] = value.Value;
        }
        return result;
    }

}
