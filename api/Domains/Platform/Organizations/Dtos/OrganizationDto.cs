// 页面路由 /platform/organizations
using API.Common.Dtos;
using API.Tools.Common;
using System.Text.Json.Serialization;

namespace API.Domains.Platform.Dtos;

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
/// 主库只读信息 不作为业务组织参与编辑或授权
/// </summary>
/// <param name="DatabaseName">主库数据库名称</param>
/// <param name="DatabaseSizeBytes">实际占用字节</param>
/// <param name="TableCount">用户表数量</param>
public sealed record CatalogDatabaseDto(string DatabaseName, long? DatabaseSizeBytes, int? TableCount);
