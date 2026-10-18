using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Common.Dtos;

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
