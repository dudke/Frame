using System.Globalization;

namespace API.Infrastructure;

/// <summary>
/// 将文件日志的 MB 配置转换为 Serilog File 输出组件支持的字节参数
/// </summary>
internal static class FileLogConfiguration
{
    /// <summary>
    /// 创建日志专用配置 不修改应用原始配置每 MB 按 1024 乘 1024 字节换算
    /// </summary>
    /// <param name="configuration">应用配置</param>
    /// <param name="contentRoot">应用内容目录 避免日志随启动终端目录漂移</param>
    /// <returns>转换为组件参数后的日志配置</returns>
    public static IConfigurationRoot Create(IConfiguration configuration, string contentRoot)
    {
        const string suffix = ":fileSizeLimitMB";
        var entries = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in configuration.GetSection("Serilog").AsEnumerable())
        {
            if (!item.Key.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                entries[item.Key] = item.Key.EndsWith(":Args:path", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(item.Value)
                    ? Path.GetFullPath(item.Value, contentRoot) : item.Value;
        }
        foreach (var item in configuration.GetSection("Serilog").AsEnumerable()
                     .Where(item => item.Key.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
        {
            if (!long.TryParse(item.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var megabytes)
                || megabytes <= 0 || megabytes > long.MaxValue / (1024L * 1024L))
                throw new InvalidOperationException($"日志配置 {item.Key} 必须是有效的正整数，单位为 MB。");
            entries[item.Key[..^suffix.Length] + ":fileSizeLimitBytes"] =
                (megabytes * 1024L * 1024L).ToString(CultureInfo.InvariantCulture);
        }
        return new ConfigurationBuilder().AddInMemoryCollection(entries).Build();
    }
}
