// 页面路由 /system/users
using API.Common.Dtos;
using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Domains.SystemManagement.Dtos;

/// <summary>
/// 用户模块保存与查询对象
/// </summary>
public sealed class UserDto : BaseDto
{
    /// <summary>邮箱验证请求标识。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? EmailChallengeId { get; set; }
    /// <summary>邮箱验证码。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? EmailCode { get; set; }
    /// <summary>
    /// 允许小程序选择本人有效组织
    /// </summary>
    public bool AllowAppOrganizationSelection { get; set; }
    /// <summary>
    /// 修改手机号时绑定本次验证码请求
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? PhoneChallengeId { get; set; }
    /// <summary>
    /// 修改手机号时的一次性验证码 不参与查询和导出
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? PhoneCode { get; set; }

    /// <summary>
    /// 是否管理员 仅管理员可设置
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsAdministrator { get; set; }
    /// <summary>
    /// 是否允许同端多处登录 Web 和小程序独立判断 仅平台管理员维护
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AllowMultipleSessions { get; set; }

    /// <summary>
    /// 登录账号
    /// </summary>
    public string UserName { get; set; } = "";
    /// <summary>
    /// 显示名称
    /// </summary>
    public string DisplayName { get; set; } = "";
    /// <summary>
    /// 手机号
    /// </summary>
    public string Phone { get; set; } = "";
    /// <summary>
    /// 邮箱
    /// </summary>
    public string Email { get; set; } = "";
    /// <summary>
    /// 性别
    /// </summary>
    public string Gender { get; set; } = "";
    /// <summary>
    /// 头像仅在编辑详情返回 不参与列表和导入导出
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AvatarData { get; set; }
    /// <summary>
    /// 新增时选择的所属组织 默认为当前组织 编辑不更改其他组织关系
    /// </summary>
    [System.ComponentModel.DisplayName("所属组织")]
    public long[]? OrganizationIds { get; set; }
    /// <summary>
    /// 当前组织部门
    /// </summary>
    [System.ComponentModel.DisplayName("所属部门")]
    public long? DepartmentId { get; set; }
    /// <summary>
    /// 当前组织岗位
    /// </summary>
    [System.ComponentModel.DisplayName("所属岗位")]
    public long? PositionId { get; set; }
    /// <summary>
    /// 导入时以当前组织部门编码定位
    /// </summary>
    [System.ComponentModel.DisplayName("部门编码")]
    public string? DepartmentCode { get; set; }
    /// <summary>
    /// 导入时以当前组织岗位编码定位
    /// </summary>
    [System.ComponentModel.DisplayName("岗位编码")]
    public string? PositionCode { get; set; }
    /// <summary>
    /// 当前组织成员是否启用 不改变其他组织状态
    /// </summary>
    [System.ComponentModel.DisplayName("成员启用状态")]
    public bool? MembershipEnabled { get; set; }
    /// <summary>
    /// 启用状态
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Enabled { get; set; } = true;
    /// <summary>
    /// 仅创建用户时传入 不写入查询与导出结果
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Password { get; set; }
}
