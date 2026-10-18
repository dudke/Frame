// 公共契约 响应 分页 查询及序列化
global using System.Net;
using System.ComponentModel.DataAnnotations;

namespace API.Tools.Common;
/// <summary>
/// 统一数据库驱动返回的本地时间与未指定时区时间
/// </summary>
public static class UtcTime
{
    /// <summary>
    /// 带时区时间戳统一转换为 UTC 保留原始时间点
    /// </summary>
    /// <param name="value">数据库返回时间</param>
    /// <returns>UTC 时间</returns>
    public static DateTime FromDatabase(DateTime value)
        => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
#region 公共契约
/// <summary>
/// 分页入参 页码从一开始
/// </summary>
public sealed class PageQuery : IValidatableObject
{
    /// <summary>
    /// 页码
    /// </summary>
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;
    /// <summary>
    /// 每页数量
    /// </summary>
    [Range(1, int.MaxValue)]
    public int PageSize { get; set; } = 20;
    /// <summary>
    /// 字段查询数组的 JSON 文本 只接受模块公开字段
    /// </summary>
    public string? Filters { get; set; }
    /// <summary>
    /// 检查分页乘积 避免数据库分页计算发生整数溢出
    /// </summary>
    /// <param name="validationContext">验证上下文</param>
    /// <returns>分页组合错误</returns>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if ((long)Page * PageSize > int.MaxValue)
            yield return new ValidationResult(ApiMessages.Text("分页位置过大 请缩小页码或每页数量"), [nameof(Page), nameof(PageSize)]);
    }
    /// <summary>
    /// 在非 HTTP 调用中同样执行分页校验
    /// </summary>
    public void EnsureValid()
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(this, new ValidationContext(this), errors, true))
            throw new BusinessException("分页参数无效 请缩小页码或每页数量");
    }

}
/// <summary>
/// 分页出参
/// </summary>
/// <typeparam name="T">每行数据类型</typeparam>
/// <param name="Items">当前页数据</param>
/// <param name="Total">符合条件的总数</param>
/// <param name="Page">页码</param>
/// <param name="PageSize">每页数量</param>
public sealed record PageResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
/// <summary>
/// 可预期的业务错误 由异常处理器转换为统一响应
/// </summary>
/// <param name="message">可展示给调用者的说明</param>
/// <param name="statusCode">对应 HTTP 状态</param>
/// <param name="parameters">文案占位符参数</param>
public sealed class BusinessException(string message, HttpStatusCode statusCode = HttpStatusCode.BadRequest, params object?[] parameters)
    : Exception(ApiMessages.Text(message, parameters, System.Globalization.CultureInfo.GetCultureInfo("zh-CN")))
{
    /// <summary>
    /// 未格式化文案键或兼容文案
    /// </summary>
    public string MessageTemplate { get; } = message;
    /// <summary>
    /// 文案占位符参数
    /// </summary>
    public IReadOnlyList<object?> Parameters { get; } = parameters;
    /// <summary>
    /// HTTP 状态
    /// </summary>
    public int StatusCode { get; } = (int)statusCode;
}
#endregion

/// <summary>
/// 框架可调限制 统一从 appsettings 的 Framework 节读取
/// </summary>
public sealed class FrameworkOptions
{
    /// <summary>
    /// 分页数量上限
    /// </summary>
    public int MaxPageSize { get; set; }
    /// <summary>
    /// 单次导入数据行数上限 不含表头
    /// </summary>
    public int MaxImportRows { get; set; }
    /// <summary>
    /// 单次导出行数上限
    /// </summary>
    public int MaxExportRows { get; set; }
    /// <summary>
    /// 导入文件大小上限 字节
    /// </summary>
    public int MaxUploadBytes { get; set; }
    /// <summary>
    /// 工作簿解压大小上限 字节
    /// </summary>
    public int MaxExpandedBytes { get; set; }
    /// <summary>
    /// 工作簿压缩项上限
    /// </summary>
    public int MaxWorkbookEntries { get; set; }
    /// <summary>
    /// 导入来源列数上限
    /// </summary>
    public int MaxImportColumns { get; set; }
    /// <summary>
    /// 单次查询条件上限
    /// </summary>
    public int MaxFilterCount { get; set; }
    /// <summary>
    /// 单字段多选数量上限
    /// </summary>
    public int MaxFilterValues { get; set; }
    /// <summary>
    /// 查询文本长度上限
    /// </summary>
    public int MaxFilterLength { get; set; }
    /// <summary>
    /// 树节点与授权数量上限
    /// </summary>
    public int MaxTreeNodes { get; set; }
    /// <summary>
    /// 前端导入等待秒数
    /// </summary>
    public int ImportTimeoutSeconds { get; set; }
    /// <summary>
    /// 工作台趋势天数
    /// </summary>
    public int DashboardDays { get; set; }
    /// <summary>
    /// 密码最小长度
    /// </summary>
    public int PasswordMinLength { get; set; }
    /// <summary>
    /// 密码最大长度
    /// </summary>
    public int PasswordMaxLength { get; set; }
    /// <summary>
    /// 连续失败锁定次数
    /// </summary>
    public int LockoutAttempts { get; set; }
    /// <summary>
    /// 登录锁定分钟数
    /// </summary>
    public int LockoutMinutes { get; set; }
    /// <summary>
    /// 校验必填正数及相互约束 缺失配置阻止应用启动
    /// </summary>
    public void Validate()
    {
        if (GetType().GetProperties().Any(p => (int)p.GetValue(this)! <= 0)
            || MaxTreeNodes > MaxPageSize || DashboardDays > 366 || MaxPageSize > 100000 || MaxImportRows > 100000 || MaxExportRows > 100000
            || PasswordMinLength > PasswordMaxLength || PasswordMaxLength > 200 || MaxUploadBytes > MaxExpandedBytes)
            throw new InvalidOperationException("Framework 配置无效 所有值需为正数 分页和导入导出上限不能超过十万");
    }
}
