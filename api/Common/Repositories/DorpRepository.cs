using API.Common.Entities;
using API.Domains.Platform.Entities;
using API.Infrastructure;
using API.Tools.Common;
using System.Linq.Expressions;
namespace API.Common.Repositories;

/// <summary>
/// 下拉公共仓储 只使用业务层注册的字段 不接受客户端传入表名或列名
/// </summary>
/// <param name="services">公共仓储解析</param>
public sealed class DorpRepository(IServiceProvider services)
{
    /// <summary>
    /// 名称和编码组合检索 复用数据权限并投影当前页选项
    /// </summary>
    /// <typeparam name="T">业务实体</typeparam>
    /// <param name="input">查询条件</param>
    /// <param name="organizationId">当前登录组织</param>
    /// <param name="codeField">注册编码属性</param>
    /// <param name="nameField">注册名称属性</param>
    /// <returns>当前页下拉选项</returns>
    public async Task<DorpOption[]> ListAsync<T>(DorpQuery input, long organizationId,
        string codeField, string nameField) where T : BaseEntity, new()
    {
        var codeProperty = typeof(T).GetProperty(codeField)!;
        var nameProperty = typeof(T).GetProperty(nameField)!;
        if (codeProperty.PropertyType != typeof(string) || nameProperty.PropertyType != typeof(string))
            throw new InvalidOperationException("下拉编码和名称必须注册为字符串属性");
        var row = Expression.Parameter(typeof(T), "row");
        var code = Expression.Property(row, codeProperty);
        var name = Expression.Property(row, nameProperty);
        Expression scope = DatabaseFactory.IsShared(typeof(T)) ? Expression.Constant(true) : typeof(T) == typeof(Organization)
            ? Expression.Equal(Expression.Property(row, nameof(BaseEntity.Id)), Expression.Constant(organizationId))
            : Expression.Equal(Expression.Property(row, nameof(BaseEntity.OrganizationId)), Expression.Constant((long?)organizationId, typeof(long?)));
        if (input.Ids.Length > 0)
            scope = Expression.AndAlso(scope, Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(long)],
                Expression.Constant(input.Ids), Expression.Property(row, nameof(BaseEntity.Id))));
        if (input.Ids.Length == 0 && string.IsNullOrEmpty(input.Code) && typeof(T).GetProperty("Enabled") is { PropertyType: var enabledType } enabled && enabledType == typeof(bool))
            scope = Expression.AndAlso(scope, Expression.Property(row, enabled));
        scope = Expression.AndAlso(scope, Expression.NotEqual(code, Expression.Constant("")));
        if (!string.IsNullOrEmpty(input.Code)) scope = Expression.AndAlso(scope, Expression.Equal(code, Expression.Constant(input.Code)));
        if (!string.IsNullOrWhiteSpace(input.Keyword))
        {
            var keyword = Expression.Constant(input.Keyword.Trim());
            scope = Expression.AndAlso(scope, Expression.OrElse(
                Expression.Call(code, nameof(string.Contains), Type.EmptyTypes, keyword),
                Expression.Call(name, nameof(string.Contains), Type.EmptyTypes, keyword)));
        }
        var selector = Projection<T>(row, codeField, nameField);
        return (await services.GetRequiredService<IRepository<T>>().SelectPageAsync(
            Expression.Lambda<Func<T, bool>>(scope, row), selector, input.Page, input.PageSize)).ToArray();
    }
    /// <summary>
    /// 批量转换关联编码名称 不跨组织读取 不受下拉启用状态影响
    /// </summary>
    /// <typeparam name="T">注册实体</typeparam>
    /// <param name="codes">关联编码</param>
    /// <param name="organizationId">登录组织</param>
    /// <param name="codeField">编码属性</param>
    /// <param name="nameField">名称属性</param>
    /// <returns>编码名称字典</returns>
    public async Task<Dictionary<string, string>> NamesAsync<T>(string[] codes, long organizationId, string codeField, string nameField) where T : BaseEntity, new()
    {
        var row = Expression.Parameter(typeof(T), "row");
        var code = Expression.Property(row, codeField);
        Expression predicate = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(string)], Expression.Constant(codes), code);
        if (!DatabaseFactory.IsShared(typeof(T)))
        {
            Expression scope = typeof(T) == typeof(Organization)
                ? Expression.Equal(Expression.Property(row, nameof(BaseEntity.Id)), Expression.Constant(organizationId))
                : Expression.Equal(Expression.Property(row, nameof(BaseEntity.OrganizationId)), Expression.Constant((long?)organizationId, typeof(long?)));
            predicate = Expression.AndAlso(predicate, scope);
        }
        var rows = await services.GetRequiredService<IRepository<T>>().SelectPageAsync(Expression.Lambda<Func<T, bool>>(predicate, row), Projection<T>(row, codeField, nameField), 1, codes.Length);
        var result = new Dictionary<string, string>();
        foreach (var item in rows) result[item.Code] = item.Name;
        return result;
    }
    /// <summary>
    /// 只构造标识 编码 名称三个字段的数据库投影
    /// </summary>
    /// <typeparam name="T">已注册实体</typeparam>
    /// <param name="row">表达式实体参数</param>
    /// <param name="code">编码属性</param>
    /// <param name="name">名称属性</param>
    /// <returns>必要字段投影</returns>
    private static Expression<Func<T, DorpOption>> Projection<T>(ParameterExpression row, string code, string name)
        => Expression.Lambda<Func<T, DorpOption>>(Expression.MemberInit(Expression.New(typeof(DorpOption)),
            Expression.Bind(typeof(DorpOption).GetProperty(nameof(DorpOption.Id))!, Expression.Property(row, nameof(BaseEntity.Id))),
            Expression.Bind(typeof(DorpOption).GetProperty(nameof(DorpOption.Code))!, Expression.Property(row, code)),
            Expression.Bind(typeof(DorpOption).GetProperty(nameof(DorpOption.Name))!, Expression.Property(row, name))), row);
}
