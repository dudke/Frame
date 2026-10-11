// 数据库实体 公共字段及表字段描述
using SqlSugar;

namespace API.Entities;
/// <summary>
/// 业务实体基类 时间统一使用协调世界时 软删除由业务查询过滤
/// </summary>
public abstract class BaseEntity
{
    #region 公共字段
    /// <summary>
    /// 主键 创建实体时生成雪花标识
    /// </summary>
    [SugarColumn(ColumnDescription = "主键", IsPrimaryKey = true)]
    public long Id { get; set; } = SnowFlakeSingle.Instance.NextId();
    /// <summary>
    /// 创建时间
    /// </summary>
    [SugarColumn(ColumnDescription = "创建时间", ColumnDataType = "timestamp with time zone")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>
    /// 创建用户 记录数据创建者
    /// </summary>
    [SugarColumn(ColumnDescription = "创建用户标识", IsNullable = true)]
    public long? CreatedByUserId { get; set; }
    /// <summary>
    /// 最后修改用户
    /// </summary>
    [SugarColumn(ColumnDescription = "最后修改用户", IsNullable = true)]
    public long? UpdateByUserId { get; set; }
    /// <summary>
    /// 最后修改时间 由更新操作赋值
    /// </summary>
    [SugarColumn(ColumnDescription = "修改时间", ColumnDataType = "timestamp with time zone", IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
    /// <summary>
    /// 软删除标记
    /// </summary>
    [SugarColumn(ColumnDescription = "软删除标记")]
    public bool IsDeleted { get; set; }
    /// <summary>
    /// 所属组织 用于数据范围过滤
    /// </summary>
    [SugarColumn(ColumnDescription = "所属组织标识", IsNullable = true)]
    public long? OrganizationId { get; set; }
    #endregion
}
