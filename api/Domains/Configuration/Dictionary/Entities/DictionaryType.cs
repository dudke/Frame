// 页面路由 /configuration/dictionary
using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Configuration.Entities;

/// <summary>
/// 组织业务字典类型 保存中文名称 用途与启用状态
/// </summary>
[SugarTable("sys_dictionary_type")]
[SugarIndex("ux_sys_dictionary_type_code", nameof(Code), OrderByType.Asc, true)]
public sealed class DictionaryType : BaseEntity
{
    /// <summary>
    /// 代码维护的系统字典 不允许删除
    /// </summary>
    [SugarColumn(ColumnDescription = "系统字典", DefaultValue = "false")] public bool IsSystem { get; set; }

    /// <summary>
    /// 类型编码
    /// </summary>
    [SugarColumn(Length = 100)] public string Code { get; set; } = "";
    /// <summary>
    /// 中文名称
    /// </summary>
    [SugarColumn(Length = 100)] public string Name { get; set; } = "";
    /// <summary>
    /// 业务用途说明
    /// </summary>
    [SugarColumn(Length = 1000)] public string Remark { get; set; } = "";
    /// <summary>
    /// 字典所属业务菜单 公共表示通用选项
    /// </summary>
    [SugarColumn(Length = 100, DefaultValue = "''")] public string Category { get; set; } = "公共";
    /// <summary>
    /// 停用后业务选项接口不再返回该类型的条目
    /// </summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// 程序内置字典类型 自定义字典仍使用数据库中的类型编码
/// </summary>
public enum BuiltInDictionaryType
{
    /// <summary>
    /// 通知类别
    /// </summary>
    NotificationCategory = 1
}
/// <summary>
/// 内置字典类型与持久化编码映射
/// </summary>
public static class BuiltInDictionaryTypeExtensions
{
    /// <summary>
    /// 获取兼容现有数据库与接口的字典类型编码
    /// </summary>
    /// <param name="type">内置字典类型</param>
    /// <returns>持久化类型编码</returns>
    public static string Code(this BuiltInDictionaryType type) => type switch
    {
        BuiltInDictionaryType.NotificationCategory => "notification_category",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "不支持的内置字典类型")
    };
}
