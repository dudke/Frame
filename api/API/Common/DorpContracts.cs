namespace API.Common;

/// <summary>
/// 公共下拉查询 编码用于提交 名称用于展示
/// </summary>
public sealed class DorpQuery
{
    /// <summary>
    /// 名称或编码关键字
    /// </summary>
    public string? Keyword { get; set; } = "";
    /// <summary>
    /// 已选编码 精确读取用于回显
    /// </summary>
    public string? Code { get; set; }
    /// <summary>
    /// 页码
    /// </summary>
    public int Page { get; set; } = 1;
    /// <summary>
    /// 每页数量 留空使用服务端默认配置
    /// </summary>
    public int? PageSize { get; set; }
}
/// <summary>
/// 所有资源统一的下拉选项
/// </summary>
/// <param name="Id">记录标识</param>
/// <param name="Code">提交编码</param>
/// <param name="Name">显示名称</param>
public sealed record DorpOption(long Id, string Code, string Name);
