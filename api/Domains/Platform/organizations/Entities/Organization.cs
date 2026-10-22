// 页面路由 /platform/organizations
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Platform.Entities;

/// <summary>
/// 组织信息
/// </summary>
[SugarTable("org_organization", TableDescription = "组织信息")]
[SugarIndex("ux_org_organization_code", nameof(Code), OrderByType.Asc, true)]
public sealed class Organization : BaseEntity
{
    /// <summary>
    /// 组织数据库名 由服务器根据编码生成
    /// </summary>
    [SugarColumn(ColumnDescription = "组织数据库名", Length = 63)]
    public string DatabaseName { get; set; } = "";
    /// <summary>
    /// 数据库初始化完成
    /// </summary>
    [SugarColumn(ColumnDescription = "数据库初始化完成")]
    public bool IsReady { get; set; }

    /// <summary>
    /// 组织名称
    /// </summary>
    [SugarColumn(ColumnDescription = "组织名称", Length = 100)]
    public string Name { get; set; } = "";
    /// <summary>
    /// 组织编码
    /// </summary>
    [SugarColumn(ColumnDescription = "组织编码", Length = 100)]
    public string Code { get; set; } = "";
    /// <summary>
    /// 上级组织标识
    /// </summary>
    [SugarColumn(ColumnDescription = "上级组织标识", IsNullable = true)]
    public long? ParentId { get; set; }
    /// <summary>
    /// 启用状态
    /// </summary>
    [SugarColumn(ColumnDescription = "启用状态")]
    public bool Enabled { get; set; } = true;
}
