using API.Common.Dtos;
using API.Domains.Platform.Entities;
// 代码生成公共契约 实体元数据与生成参数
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
/// 手工定义的表字段 公共审计字段由框架自动补齐
/// </summary>
public sealed class GeneratorField
{
    /// <summary>
    /// 数据库字段名称
    /// </summary>
    public string Name { get; set; } = "";
    /// <summary>
    /// 字段类型 支持文本日期整数小数布尔
    /// </summary>
    public string Type { get; set; } = "NAME";
    /// <summary>
    /// 中文字段描述
    /// </summary>
    public string Description { get; set; } = "";
    /// <summary>
    /// 英文字段名称 用于英文界面
    /// </summary>
    public string EnglishName { get; set; } = "";
    /// <summary>
    /// 是否允许为空
    /// </summary>
    public bool Nullable { get; set; } = true;
    /// <summary>
    /// 是否主键 业务字段不允许替代框架雪花主键
    /// </summary>
    public bool IsPrimaryKey { get; set; }
    /// <summary>
    /// 关联编码来源 导出显示名称并使用编码字段存储
    /// </summary>
    public string ReferenceResource { get; set; } = "";
    /// <summary>
    /// 默认常量 空表示未设置 文本空串使用空字符串
    /// </summary>
    public string? DefaultValue { get; set; }
    /// <summary>
    /// 是否出现在顶部查询区
    /// </summary>
    public bool Query { get; set; }
    /// <summary>
    /// 查询控件类型 默认跟随存储类型
    /// </summary>
    public string QueryType { get; set; } = "";
    /// <summary>
    /// 是否允许新增写入
    /// </summary>
    public bool Create { get; set; } = true;
    /// <summary>
    /// 是否允许编辑写入
    /// </summary>
    public bool Edit { get; set; } = true;
}
/// <summary>
/// 代码生成输入 单表或主子表
/// </summary>
public sealed class GeneratorInput
{
    /// <summary>
    /// 主表名称 小写下划线
    /// </summary>
    public string TableName { get; set; } = "";
    /// <summary>
    /// 是否组织业务表 关闭时生成主库共享配置表
    /// </summary>
    public bool IsBusinessTable { get; set; } = true;
    /// <summary>
    /// 模块中文名称
    /// </summary>
    public string Description { get; set; } = "";
    /// <summary>
    /// 模块英文名称
    /// </summary>
    public string EnglishName { get; set; } = "";
    /// <summary>
    /// 备注
    /// </summary>
    public string Remark { get; set; } = "";
    /// <summary>
    /// 页面所属上级菜单
    /// </summary>
    public long? ParentMenuId { get; set; }
    /// <summary>
    /// 是否自动创建页面及按钮菜单
    /// </summary>
    public bool CreateMenu { get; set; } = true;
    /// <summary>
    /// 主表字段
    /// </summary>
    public List<GeneratorField> Fields { get; set; } = [];
    /// <summary>
    /// 主表联合索引字段 按选择顺序排列
    /// </summary>
    public List<string> IndexFields { get; set; } = [];
    /// <summary>
    /// 子表名称 为空时生成单表
    /// </summary>
    public string DetailTableName { get; set; } = "";
    /// <summary>
    /// 子表中文描述
    /// </summary>
    public string DetailDescription { get; set; } = "";
    /// <summary>
    /// 子表字段 主表标识自动创建
    /// </summary>
    public List<GeneratorField> DetailFields { get; set; } = [];
    /// <summary>
    /// 子表联合索引字段 按选择顺序排列
    /// </summary>
    public List<string> DetailIndexFields { get; set; } = [];
}
/// <summary>
/// 生成文件预览
/// </summary>
/// <param name="Path">相对项目根目录路径</param>
/// <param name="Content">文件内容</param>
public sealed record GeneratedFile(string Path, string Content);

/// <summary>
/// 历史详情 结构及源码均为操作时保存的快照
/// </summary>
/// <param name="Record">操作记录</param>
/// <param name="Input">表结构快照</param>
/// <param name="Files">前后端源码快照</param>
public sealed record GeneratorHistoryDetail(CodeGenerationHistory Record, GeneratorInput Input, List<GeneratedFile> Files);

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
