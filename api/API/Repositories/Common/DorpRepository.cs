using API.Common;
using API.Entities;
using API.Infrastructure;
using System.Linq.Expressions;
namespace API.Repositories;

/// <summary>
/// 下拉公共仓储 只使用业务层注册的字段 不接受客户端传入表名或列名
/// </summary>
/// <param name="services">公共仓储解析</param>
public sealed class DorpRepository(IServiceProvider services)
{
    /// <summary>
    /// 名称和编码组合检索 复用分页及删除过滤 并显式限制当前组织
    /// </summary>
    /// <typeparam name="T">业务实体</typeparam>
    /// <param name="input">查询条件</param>
    /// <param name="page">已校验分页</param>
    /// <param name="organizationId">当前登录组织</param>
    /// <param name="codeField">注册编码属性</param>
    /// <param name="nameField">注册名称属性</param>
    /// <returns>统一下拉分页</returns>
    public async Task<PageResponse<DorpOption>> PageAsync<T>(DorpQuery input, PageQuery page, long organizationId,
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
        if (typeof(T).GetProperty("Enabled") is { PropertyType: var enabledType } enabled && enabledType == typeof(bool))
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
        var result = await services.GetRequiredService<IRepository<T>>().PageAsync(page, Expression.Lambda<Func<T, bool>>(scope, row));
        var options = result.Items.Select(item => {
            var value = (string?)codeProperty.GetValue(item) ?? "";
            var label = (string?)nameProperty.GetValue(item);
            return new DorpOption(item.Id, value, string.IsNullOrWhiteSpace(label) ? value : label);
        }).ToArray();
        return new(options, result.Total, result.Page, result.PageSize);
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
        var rows = await services.GetRequiredService<IRepository<T>>().ListAsync(Expression.Lambda<Func<T, bool>>(predicate, row), codes.Length);
        var result = new Dictionary<string, string>();
        foreach (var item in rows) result[(string)typeof(T).GetProperty(codeField)!.GetValue(item)!] = (string?)typeof(T).GetProperty(nameField)!.GetValue(item) ?? "";
        return result;
    }

}
