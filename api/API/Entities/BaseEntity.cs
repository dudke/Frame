using SqlSugar;

namespace API.Entities;
/// <summary>
/// 业务实体基类 时间统一使用协调世界时 软删除由业务查询过滤
/// </summary>
public abstract class BaseEntity
{
    #region 公共字段
    /// <summary>
    /// 主键 创建实体时生成全局唯一标识
    /// </summary>
    [SugarColumn(ColumnDescription = "主键", IsPrimaryKey = true)]
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>
    /// 创建时间
    /// </summary>
    [SugarColumn(ColumnDescription = "创建时间", ColumnDataType = "timestamp with time zone")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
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
    #endregion
}