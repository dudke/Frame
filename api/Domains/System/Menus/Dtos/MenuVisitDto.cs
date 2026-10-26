// 页面路由 /system/menus
using System.ComponentModel.DataAnnotations;

namespace API.Domains.SystemManagement.Dtos;

/// <summary>
/// 页面进入事件 账号组织和次数不接受客户端传入
/// </summary>
/// <param name="MenuCode">已进入页面的菜单编码</param>
/// <param name="VisitId">本次页面进入事件标识</param>
public sealed record MenuVisitInput([Required, MaxLength(100)] string MenuCode, Guid VisitId);

/// <summary>
/// 本人最近访问的已授权菜单
/// </summary>
/// <param name="Code">菜单编码</param>
/// <param name="Name">当前菜单名称</param>
/// <param name="Path">当前菜单路径</param>
/// <param name="VisitCount">本人在该组织的访问次数</param>
/// <param name="LastVisitedAt">最后访问时间</param>
public sealed record MenuVisitDto(string Code, string Name, string Path, long VisitCount, DateTime LastVisitedAt);
