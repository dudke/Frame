using API.Common.Dtos;
using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Domains.SystemManagement.Dtos;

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
    /// 是否允许多处登录 仅平台管理员维护
    /// </summary>
    public bool AllowMultipleSessions { get; set; }

    /// <summary>
    /// 登录账号
    /// </summary>
    public string UserName { get; set; } = "";
    /// <summary>
    /// 显示名称
    /// </summary>
    public string DisplayName { get; set; } = "";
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
