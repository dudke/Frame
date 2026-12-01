using API.Domains.OrganizationManagement.Dtos;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.Platform.Dtos;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Dtos;
using API.Domains.SystemManagement.Entities;
// 公共契约 响应 分页 查询及序列化
using SqlSugar;
using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using System.Globalization;
namespace API.Tools.Common;
/// <summary>
/// 前后端共享字段定义 查询及导入只接受此白名单
/// </summary>
/// <param name="Key">属性名</param>
/// <param name="Label">原始字段说明 展示时按请求语言翻译</param>
/// <param name="Type">字段类型</param>
/// <param name="Searchable">可查询</param>
/// <param name="Importable">可导入</param>
public sealed record FieldDefinition(string Key, string Label, string Type, bool Searchable, bool Importable);
/// <summary>
/// 全局字段查询条件 字段与运算符均经过服务端白名单校验
/// </summary>
/// <param name="Field">字段名</param>
/// <param name="Operator">模糊 准确 不包含 多选 日期范围或空值运算符编码</param>
/// <param name="Values">文本值集合 日期使用带时区的 ISO 格式</param>
public sealed record FieldFilter(string Field, string Operator, string[] Values);
/// <summary>
/// DTO 决定公开字段 实体说明决定显示元数据
/// </summary>
public static class FieldCatalog
{
    /// <summary>
    /// 按实体类型缓存查询字段元数据 不缓存授权结果
    /// </summary>
    private static readonly ConcurrentDictionary<Type, FieldDefinition[]> Cache = new();
    /// <summary>
    /// 实体与公开数据传输类型的注册映射
    /// </summary>
    private static readonly Dictionary<Type, Type> Dtos = new()
    {
        [typeof(Department)] = typeof(DepartmentDto), [typeof(User)] = typeof(UserDto), [typeof(Role)] = typeof(RoleDto), [typeof(Menu)] = typeof(MenuDto),
        [typeof(Organization)] = typeof(OrganizationDto), [typeof(Position)] = typeof(PositionDto)
    };
    /// <summary>
    /// 读取模块字段 缓存不包含用户或组织数据
    /// </summary>
    /// <param name="entity">实体类型</param>
    /// <returns>公开字段</returns>
    public static FieldDefinition[] For(Type entity) => Cache.GetOrAdd(entity, Build);
    /// <summary>
    /// 根据公开模型和实体说明构建字段元数据
    /// </summary>
    /// <param name="entity">实体类型</param>
    /// <returns>字段定义</returns>
    private static FieldDefinition[] Build(Type entity)
    {
        var generated = entity.Assembly.GetTypes().FirstOrDefault(type => type.GetCustomAttribute<GeneratedEntityAttribute>()?.EntityType == entity);
        var dto = Dtos.GetValueOrDefault(entity, generated ?? entity);
        return dto.GetProperties().Where(p => p.Name is not ("IsDeleted" or "Details" or "PhoneChallengeId" or "PhoneCode" or "EmailChallengeId" or "EmailCode" or "ProtectedInitialPassword")).Select(p =>
        {
            var property = entity.GetProperty(p.Name);
            var label = p.Name == "Password" ? "初始密码" : property?.GetCustomAttribute<SugarColumn>()?.ColumnDescription
                ?? p.GetCustomAttribute<System.ComponentModel.DisplayNameAttribute>()?.DisplayName ?? throw new InvalidOperationException($"{entity.Name}.{p.Name} 缺少中文字段说明");
            var type = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            return new FieldDefinition(JsonNamingPolicy.CamelCase.ConvertName(p.Name), label,
                type == typeof(string) ? "text" : type == typeof(DateTime) ? "date" : type == typeof(bool) ? "boolean" : "number",
                property is not null && p.Name != "Password", (property is not null || entity == typeof(User) && p.Name == "Password" || entity == typeof(User) && (p.Name is "DepartmentCode" or "PositionCode" or "MembershipEnabled")) && (Dtos.ContainsKey(entity) || generated is not null) && p.Name != "Id" && !p.Name.EndsWith("Id", StringComparison.Ordinal) && p.Name is not ("MasterId" or "DatabaseName" or "CreatedAt" or "UpdatedAt" or "UpdateByUserId" or "OrganizationId") && (generated is null || p.Name == "Id" || p.GetCustomAttribute<GeneratedWriteAttribute>() is { } flags && (flags.Create || flags.Edit)));
        }).ToArray();
    }
    /// <summary>
    /// 获取中文显示名
    /// </summary>
    /// <param name="entity">实体类型</param>
    /// <param name="name">属性名</param>
    /// <returns>中文名称</returns>
    public static string Label(Type entity, string name) => For(entity).Single(x => x.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Label;
    /// <summary>
    /// 将公开字段查询转换为参数化表达式
    /// </summary>
    /// <typeparam name="T">实体类型</typeparam>
    /// <param name="json">条件 JSON</param>
    /// <param name="options">查询限制</param>
    /// <param name="exposes">当前身份的字段可见性限制</param>
    /// <param name="definitions">领域显式声明的公开查询字段 为空时读取模型元数据</param>
    /// <returns>组合查询表达式</returns>
    public static Expression<Func<T, bool>>? Predicate<T>(string? json, FrameworkOptions options, Func<string, bool>? exposes = null, IReadOnlyList<FieldDefinition>? definitions = null)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        FieldFilter[] filters;
        try { filters = JsonSerializer.Deserialize<FieldFilter[]>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? []; }
        catch (JsonException) { throw new BusinessException("字段查询格式错误"); }
        if (filters.Length > options.MaxFilterCount) throw new BusinessException("查询条件数量超限");
        var row = Expression.Parameter(typeof(T), "row");
        Expression body = Expression.Constant(true);
        foreach (var filter in filters)
        {
            if (filter is null || string.IsNullOrWhiteSpace(filter.Field)) throw new BusinessException("查询字段不能为空");
            var field = (definitions ?? For(typeof(T))).FirstOrDefault(x => x.Searchable && (exposes is null || exposes(x.Key)) && x.Key.Equals(filter.Field, StringComparison.OrdinalIgnoreCase))
                ?? throw new BusinessException("不支持的查询字段 {0}", HttpStatusCode.BadRequest, filter.Field);
            var property = typeof(T).GetProperty(field.Key, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)!;
            var member = Expression.Property(row, property);
            var values = filter.Values ?? [];
            if (values.Length > options.MaxFilterValues || values.Any(x => x is null || x.Length > options.MaxFilterLength)) throw new BusinessException("查询值数量或长度超限");
            Expression condition;
            if (filter.Operator == "isNull" && Nullable.GetUnderlyingType(property.PropertyType) is not null)
                condition = Expression.Equal(member, Expression.Constant(null, property.PropertyType));
            else if (field.Type == "text")
            {
                if (values.Length == 0 || (filter.Operator != "in" && values.Length != 1)) throw new BusinessException("请填写查询值");
                var value = Expression.Constant(values[0]);
                var notNull = Expression.NotEqual(member, Expression.Constant(null, typeof(string)));
                condition = filter.Operator switch
                {
                    "contains" => Expression.AndAlso(notNull, Expression.Call(member, nameof(string.Contains), Type.EmptyTypes, value)),
                    "notContains" => Expression.OrElse(Expression.Equal(member, Expression.Constant(null, typeof(string))), Expression.Not(Expression.Call(member, nameof(string.Contains), Type.EmptyTypes, value))),
                    "eq" => Expression.Equal(member, value),
                    "in" => Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(string)], Expression.Constant(values), member),
                    _ => throw new BusinessException("字符字段只支持模糊 准确 不包含 多选")
                };
            }
            else
            {
                try
                {
                    condition = filter.Operator switch
                    {
                        "eq" when values.Length == 1 => Expression.Equal(member, Value(values[0], property.PropertyType)),
                        "gte" when (field.Type is "number" or "date") && values.Length == 1 => Expression.GreaterThanOrEqual(member, Value(values[0], property.PropertyType)),
                        "lte" when field.Type == "number" && values.Length == 1 => Expression.LessThanOrEqual(member, Value(values[0], property.PropertyType)),
                        "lt" when field.Type == "date" && values.Length == 1 => Expression.LessThan(member, Value(values[0], property.PropertyType)),
                        "range" when field.Type == "date" && values.Length == 2 => Expression.AndAlso(Expression.GreaterThanOrEqual(member, Value(values[0], property.PropertyType)), Expression.LessThan(member, Value(values[1], property.PropertyType))),
                        _ => throw new BusinessException("字段查询运算符或值不正确")
                    };
                }
                catch (Exception error) when (error is FormatException or OverflowException or ArgumentException or InvalidOperationException) { throw new BusinessException("{0}查询值格式错误", HttpStatusCode.BadRequest, field.Key); }
            }
            body = Expression.AndAlso(body, condition);
        }
        return Expression.Lambda<Func<T, bool>>(body, row);
    }
    /// <summary>
    /// 将查询文本转换为属性类型 日期统一转换为 UTC
    /// </summary>
    /// <param name="value">查询值</param>
    /// <param name="propertyType">属性类型</param>
    /// <returns>类型匹配的常量</returns>
    private static Expression Value(string value, Type propertyType)
    {
        var type = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
        object parsed = type == typeof(DateTime) ? DateTimeOffset.Parse(value, CultureInfo.InvariantCulture).UtcDateTime : type.IsEnum ? Enum.Parse(type, value, true) : Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
        var constant = Expression.Constant(parsed, type);
        return type == propertyType ? constant : Expression.Convert(constant, propertyType);
    }
}
