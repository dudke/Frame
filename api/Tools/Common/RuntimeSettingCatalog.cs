namespace API.Tools.Common;
/// <summary>
/// 可热更新的组织参数白名单 密钥和启动参数不进入维护接口
/// </summary>
public static class RuntimeSettingCatalog
{
    /// <summary>
    /// 参数定义与单位 所有值仍受 Framework 关联约束校验
    /// </summary>
    public static readonly RuntimeSettingDefinition[] Definitions = [
        new("MaxPageSize", "分页数量上限", 1, 100000, "条", "限制单次列表返回数量"),
        new("MaxImportRows", "导入行数上限", 1, 100000, "行", "不含表头 超过后拒绝整批导入"),
        new("MaxExportRows", "导出行数上限", 1, 100000, "行", "限制单次导出数据量"),
        new("MaxUploadBytes", "上传大小上限", 1, 2047, "MB", "组织上限不能超过配置文件中的服务上传上限"),
        new("MaxExpandedBytes", "工作簿解压大小上限", 1, 2047, "MB", "限制工作簿解压后的数据大小"),
        new("MaxWorkbookEntries", "工作簿压缩项上限", 1, 100000, "项", "限制工作簿内部压缩项数量"),
        new("MaxImportColumns", "导入列数上限", 1, 16384, "列", "限制导入来源列数量"),
        new("MaxFilterCount", "查询条件上限", 1, 100, "个", "限制一次请求中的查询条件数量"),
        new("MaxFilterValues", "多选查询值上限", 1, 10000, "个", "限制单个字段的多选值数量"),
        new("MaxFilterLength", "查询文本长度上限", 1, 10000, "字符", "限制单个查询文本长度"),
        new("MaxTreeNodes", "树节点数量上限", 1, 100000, "个", "不能大于分页数量上限"),
        new("ImportTimeoutSeconds", "导入等待时间", 1, 3600, "秒", "控制前端等待导入接口结果的时间"),
        new("DashboardDays", "趋势统计天数", 1, 366, "天", "控制工作台趋势图统计范围")
    ];
    /// <summary>
    /// 对完整参数组合执行关联校验
    /// </summary>
    /// <param name="options">候选请求参数</param>
    /// <param name="uploadCeiling">服务端上传硬上限</param>
    public static void Validate(FrameworkOptions options, int uploadCeiling)
    {
        options.Validate();
        if (options.MaxUploadBytes > uploadCeiling) throw new InvalidOperationException("上传大小不能超过服务配置上限");
        foreach (var item in Definitions)
        {
            var value = (int)typeof(FrameworkOptions).GetProperty(item.Property)!.GetValue(options)! / item.Scale;
            if (value < item.Minimum || value > item.Maximum) throw new InvalidOperationException(item.Name + "超出允许范围");
        }
    }
}
/// <summary>
/// 热更新参数描述
/// </summary>
/// <param name="Property">对应配置属性</param>
/// <param name="Name">显示名称</param>
/// <param name="Minimum">允许的最小值</param>
/// <param name="Maximum">允许的最大值</param>
/// <param name="Unit">计量单位</param>
/// <param name="Description">配置说明</param>
public sealed record RuntimeSettingDefinition(string Property, string Name, int Minimum, int Maximum, string Unit, string Description)
{
    /// <summary>
    /// 系统配置存储编码
    /// </summary>
    public string Code => "runtime:framework:" + (Unit == "MB" ? Property.Replace("Bytes", "Megabytes", StringComparison.Ordinal) : Property);
    /// <summary>
    /// 容量配置以 MB 保存 仅应用到运行限制时统一转换为字节
    /// </summary>
    public int Scale => Unit == "MB" ? 1024 * 1024 : 1;
}
