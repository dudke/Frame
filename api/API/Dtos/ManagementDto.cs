// 接口契约 管理与认证入参出参
using API.Common;
using System.Text.Json.Serialization;

namespace API.Dtos;

#region 管理模块入参与出参
/// <summary>
/// 公共 DTO 审计字段由服务端设置
/// </summary>
public class BaseDto
{
    /// <summary>
    /// 主键
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; }
    /// <summary>
    /// 最后修改用户 由服务端从已验证的身份赋值
    /// </summary>
    public long? UpdateByUserId { get; set; }
    /// <summary>
    /// 最后修改时间
    /// </summary>
    public DateTime? UpdatedAt { get; set; }
    /// <summary>
    /// 所属组织
    /// </summary>
    public long? OrganizationId { get; set; }
}
/// <summary>
/// 用户模块保存与查询对象
/// </summary>
public sealed class UserDto : BaseDto
{
    /// <summary>
    /// 是否管理员 仅管理员可设置
    /// </summary>
    public bool IsAdministrator { get; set; }

    /// <summary>
    /// 登录账号
    /// </summary>
    public string UserName { get; set; } = "";
    /// <summary>
    /// 显示名称
    /// </summary>
    public string DisplayName { get; set; } = "";
    /// <summary>
    /// 岗位标识
    /// </summary>
    public long? PositionId { get; set; }
    /// <summary>
    /// 启用状态
    /// </summary>
    public bool Enabled { get; set; } = true;
    /// <summary>
    /// 仅创建用户时传入 不写入查询与导出结果
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Password { get; set; }
}
/// <summary>
/// 角色模块保存与查询对象
/// </summary>
public sealed class RoleDto : BaseDto
{
    /// <summary>
    /// 角色名称
    /// </summary>
    public string Name { get; set; } = "";
    /// <summary>
    /// 角色编码
    /// </summary>
    public string Code { get; set; } = "";
    /// <summary>
    /// 启用状态
    /// </summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// 菜单模块保存与查询对象
/// </summary>
public sealed class MenuDto : BaseDto
{
    /// <summary>
    /// 菜单名称
    /// </summary>
    public string Name { get; set; } = "";
    /// <summary>
    /// 菜单编码
    /// </summary>
    public string Code { get; set; } = "";
    /// <summary>
    /// 上级菜单标识
    /// </summary>
    public long? ParentId { get; set; }
    /// <summary>
    /// 前端路径
    /// </summary>
    public string Path { get; set; } = "";
    /// <summary>
    /// 前端组件
    /// </summary>
    public string Component { get; set; } = "";
    /// <summary>
    /// 关联权限编码
    /// </summary>
    public string PermissionCode { get; set; } = "";
    /// <summary>
    /// 菜单类型 目录 菜单 按钮
    /// </summary>
    public string Kind { get; set; } = "menu";
    /// <summary>
    /// 排序
    /// </summary>
    public int Sort { get; set; }
    /// <summary>
    /// 启用状态
    /// </summary>
    public bool Enabled { get; set; } = true;
}
/// <summary>
/// 组织模块保存与查询对象
/// </summary>
public sealed class OrganizationDto : BaseDto
{
    /// <summary>
    /// 数据库占用字节 查询时实时读取 不保存到组织表
    /// </summary>
    [System.ComponentModel.DisplayName("数据库占用大小")]
    public long? DatabaseSizeBytes { get; set; }
    /// <summary>
    /// 用户表数量 无法连接时为空
    /// </summary>
    [System.ComponentModel.DisplayName("表数量")]
    public int? TableCount { get; set; }
    /// <summary>
    /// 组织数据库名 只读
    /// </summary>
    public string DatabaseName { get; set; } = "";

    /// <summary>
    /// 组织名称
    /// </summary>
    public string Name { get; set; } = "";
    /// <summary>
    /// 组织编码
    /// </summary>
    public string Code { get; set; } = "";
    /// <summary>
    /// 上级组织标识
    /// </summary>
    public long? ParentId { get; set; }
    /// <summary>
    /// 启用状态
    /// </summary>
    public bool Enabled { get; set; } = true;
}
/// <summary>
/// 岗位模块保存与查询对象
/// </summary>
public sealed class PositionDto : BaseDto
{
    /// <summary>
    /// 岗位名称
    /// </summary>
    public string Name { get; set; } = "";
    /// <summary>
    /// 岗位编码
    /// </summary>
    public string Code { get; set; } = "";
    /// <summary>
    /// 启用状态
    /// </summary>
    public bool Enabled { get; set; } = true;
}
/// <summary>
/// 批量关联标识
/// </summary>
public sealed class IdsDto
{
    /// <summary>
    /// 角色或菜单标识集合 空数组表示解除关联
    /// </summary>
    public long[] Ids { get; set; } = [];
}
/// <summary>
/// 管理员重置密码与本人修改密码
/// </summary>
public sealed class PasswordDto
{
    /// <summary>
    /// 新密码
    /// </summary>
    public string Password { get; set; } = "";
    /// <summary>
    /// 本人修改密码时必须填写原密码
    /// </summary>
    public string? CurrentPassword { get; set; }
}
#endregion

/// <summary>
/// 工作簿来源列 以坐标而不是名称识别 防止重复表头混淆
/// </summary>
/// <param name="Column">列坐标</param>
/// <param name="Label">表头内容</param>
public sealed record ImportSourceColumn(string Column, string Label);
/// <summary>
/// 一对一导入映射
/// </summary>
/// <param name="SourceColumn">来源列坐标</param>
/// <param name="TargetField">目标公开字段</param>
public sealed record ImportColumnMapping(string SourceColumn, string TargetField);
/// <summary>
/// 导入预览 不缓存上传文件或解析数据
/// </summary>
/// <param name="Columns">来源列</param>
/// <param name="Fields">允许导入的目标字段</param>
/// <param name="MaxRows">数据行数上限</param>
public sealed record ImportPreview(ImportSourceColumn[] Columns, FieldDefinition[] Fields, int MaxRows);
