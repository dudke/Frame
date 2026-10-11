using API.Infrastructure;
using Npgsql;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace API.Services;

/// <summary>
/// 工作台服务主机监控 仅读取系统指标 不启动外部命令
/// </summary>
/// <param name="factory">数据库连接工厂</param>
/// <param name="organization">当前组织</param>
/// <param name="environment">服务目录</param>
/// <param name="configuration">采样配置</param>
public sealed class SystemMonitorService(DatabaseFactory factory, OrganizationContext organization,
    IHostEnvironment environment, IConfiguration configuration)
{
    /// <summary>
    /// 读取主机 CPU 服务所在磁盘 进程内存和主库组织库状态
    /// </summary>
    /// <returns>实时监控快照 不可读取指标返回空值</returns>
    public async Task<object> SnapshotAsync()
    {
        var cpuTask = CpuAsync();
        var catalogTask = DatabaseAvailableAsync(factory.CatalogName);
        var tenantTask = DatabaseAvailableAsync(organization.DatabaseName ?? throw new InvalidOperationException("缺少登录组织数据库"));
        long? diskTotalBytes = null;
        long? diskFreeBytes = null;
        var diskName = Path.GetPathRoot(environment.ContentRootPath) ?? "";
        try
        {
            var drive = new DriveInfo(diskName);
            if (drive.IsReady) { diskTotalBytes = drive.TotalSize; diskFreeBytes = drive.AvailableFreeSpace; }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { }
        using var process = Process.GetCurrentProcess();
        var startedAt = process.StartTime.ToUniversalTime();
        var catalogAvailable = await catalogTask;
        var tenantAvailable = await tenantTask;
        return new
        {
            cpuPercent = await cpuTask,
            diskName, diskTotalBytes, diskFreeBytes,
            processMemoryBytes = process.WorkingSet64,
            uptimeSeconds = (long)(DateTime.UtcNow - startedAt).TotalSeconds,
            startedAt, sampledAt = DateTime.UtcNow,
            catalogAvailable, tenantAvailable,
            status = catalogAvailable && tenantAvailable ? "running" : "degraded"
        };
    }

    /// <summary>
    /// 使用独立短连接检查数据库 不影响当前请求事务
    /// </summary>
    /// <param name="database">服务端确定的数据库</param>
    /// <returns>是否可访问</returns>
    private async Task<bool> DatabaseAvailableAsync(string database)
    {
        var timeout = Math.Clamp(configuration.GetValue<int>("Monitoring:DatabaseTimeoutSeconds", 3), 1, 15);
        try
        {
            var builder = new NpgsqlConnectionStringBuilder(factory.ConnectionString(database)) { Timeout = timeout, CommandTimeout = timeout };
            await using var connection = new NpgsqlConnection(builder.ConnectionString);
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(timeout));
            await connection.OpenAsync(cancellation.Token);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            await command.ExecuteScalarAsync(cancellation.Token);
            return true;
        }
        catch (Exception error) when (error is NpgsqlException or OperationCanceledException or TimeoutException) { return false; }
    }

    /// <summary>
    /// 两次读取系统 CPU 累计时间计算区间占用 支持 Windows 和 Linux
    /// </summary>
    /// <returns>主机 CPU 百分比 不支持或读取失败返回空值</returns>
    private async Task<double?> CpuAsync()
    {
        try
        {
            var before = CpuTimes();
            if (before is null) return null;
            await Task.Delay(Math.Clamp(configuration.GetValue<int>("Monitoring:CpuSampleMilliseconds", 250), 100, 2000));
            var after = CpuTimes();
            if (after is null || after.Value.Total <= before.Value.Total || after.Value.Idle < before.Value.Idle) return null;
            return Math.Round(Math.Clamp(100d * (1d - (double)(after.Value.Idle - before.Value.Idle) / (after.Value.Total - before.Value.Total)), 0, 100), 1);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException or OverflowException) { return null; }
    }

    /// <summary>
    /// 读取操作系统累计 CPU 时间 Windows 内核时间包含空闲时间
    /// </summary>
    /// <returns>空闲时间与总时间</returns>
    private static (ulong Idle, ulong Total)? CpuTimes()
    {
        if (OperatingSystem.IsWindows())
            return GetSystemTimes(out var idle, out var kernel, out var user) ? (idle, kernel + user) : null;
        if (OperatingSystem.IsLinux())
        {
            var values = File.ReadLines("/proc/stat").First().Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Skip(1).Take(8).Select(value => ulong.Parse(value, CultureInfo.InvariantCulture)).ToArray();
            if (values.Length < 4) return null;
            return (values[3] + (values.Length > 4 ? values[4] : 0), values.Aggregate(0UL, (sum, value) => sum + value));
        }
        return null;
    }

    /// <summary>
    /// Windows 系统 CPU 累计时间接口
    /// </summary>
    /// <param name="idle">空闲时间</param>
    /// <param name="kernel">内核时间</param>
    /// <param name="user">用户时间</param>
    /// <returns>是否成功</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
}
