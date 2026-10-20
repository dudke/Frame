namespace API.Tools.Common;

/// <summary>
/// 公共下拉查询 编码用于提交 名称用于展示
/// </summary>
public sealed class DorpQuery
{
    /// <summary>
    /// 从一开始的页码
    /// </summary>
    public int Page { get; set; } = 1;
    /// <summary>
    /// 每页选项数 最大二百且不超过组织分页限制
    /// </summary>
    public int PageSize { get; set; } = 50;
    /// <summary>
    /// 当前页关联标识 仅用于有权限记录的精确回显
    /// </summary>
    public long[] Ids { get; set; } = [];
    /// <summary>
    /// 受控业务表单资源 仅允许后端登记的关联来源
    /// </summary>
    public string? Consumer { get; set; }
    /// <summary>
    /// 业务动作 各来源独立校验 read create update move 等固定值
    /// </summary>
    public string Action { get; set; } = "create";
    /// <summary>
    /// 名称或编码关键字
    /// </summary>
    public string? Keyword { get; set; } = "";
    /// <summary>
    /// 已选编码 精确读取用于回显
    /// </summary>
    public string? Code { get; set; }

}
/// <summary>
/// 所有资源统一的下拉选项
/// </summary>
/// <param name="Id">记录标识</param>
/// <param name="Code">提交编码</param>
/// <param name="Name">显示名称</param>
public sealed record DorpOption(long Id, string Code, string Name)
{
    /// <summary>
    /// 供 ORM 字段投影使用
    /// </summary>
    public DorpOption() : this(0, "", "") { }
}
