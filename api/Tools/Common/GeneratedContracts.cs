using API.Common.Dtos;
// 生成模块的公共实体元数据与字段契约
namespace API.Tools.Common;

/// <summary>
/// 生成模块的公开模型关联 用于自动注册及字段白名单
/// </summary>
/// <param name="entityType">数据库实体类型</param>
[AttributeUsage(AttributeTargets.Class)]
public sealed class GeneratedEntityAttribute(Type entityType) : Attribute
{
    /// <summary>
    /// 关联实体类型
    /// </summary>
    public Type EntityType { get; } = entityType;
}

/// <summary>
/// 生成字段的写入权限 新增与编辑独立控制
/// </summary>
/// <param name="create">允许新增写入</param>
/// <param name="edit">允许编辑写入</param>
[AttributeUsage(AttributeTargets.Property)]
public sealed class GeneratedWriteAttribute(bool create, bool edit) : Attribute
{
    /// <summary>
    /// 新增可写
    /// </summary>
    public bool Create { get; } = create;
    /// <summary>
    /// 编辑可写
    /// </summary>
    public bool Edit { get; } = edit;
}

/// <summary>
/// 主子表明细实体接口
/// </summary>
public interface IDetailEntity
{
    /// <summary>
    /// 主表标识 由服务端绑定
    /// </summary>
    long MasterId { get; set; }
}

/// <summary>
/// 主子表保存契约
/// </summary>
/// <typeparam name="TDetail">明细公开模型</typeparam>
public interface IMasterDto<TDetail> where TDetail : BaseDto, new()
{
    /// <summary>
    /// 明细集合 空集合表示移除全部明细
    /// </summary>
    List<TDetail> Details { get; set; }
}

/// <summary>
/// 主库共享配置表标记 数据跨组织共享 动作权限仍由当前组织授权
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class SharedConfigurationAttribute : Attribute { }

/// <summary>
/// 编码关联字段 导出时使用目标资源名称
/// </summary>
/// <param name="resource">目标资源编码</param>
[AttributeUsage(AttributeTargets.Property)]
public sealed class CodeReferenceAttribute(string resource) : Attribute
{
    /// <summary>
    /// 目标下拉资源
    /// </summary>
    public string Resource { get; } = resource;
}
