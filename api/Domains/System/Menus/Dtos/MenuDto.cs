// 页面路由 /system/menus
using API.Common.Dtos;
using API.Domains.SystemManagement.Entities;
using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Domains.SystemManagement.Dtos;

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
