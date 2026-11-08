// 页面路由 /
using API.Common.Services;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
using API.Infrastructure;
using Npgsql;
using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace API.Domains.Dashboard.Services;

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
    /// 串行执行处理器采样 保证前后计数一致
    /// </summary>
    private static readonly object CpuGate = new();
    /// <summary>
    /// 上次采样的处理器空闲时间和总时间
    /// </summary>
    private static (ulong Idle, ulong Total)? previousCpu;
    /// <summary>
    /// 上次处理器采样的单调时钟值
    /// </summary>
    private static long previousCpuRead;
    /// <summary>
    /// 最近一次有效的处理器占用率
    /// </summary>
    private static double? lastCpuPercent;
    private static readonly object NetworkGate = new();
    private static Dictionary<string, (long Received, long Sent)>? previousNetwork;
    private static long previousNetworkRead;
    private static double? lastNetworkRate;
    /// <summary>
    /// 读取主机 CPU 服务所在磁盘 进程内存和主库组织库状态
    /// </summary>
    /// <returns>实时监控快照 不可读取指标返回空值</returns>
    public async Task<object> SnapshotAsync()
    {
        var cpuPercent = CpuPercent();
        var (memoryTotalBytes, memoryAvailableBytes) = Memory();
        var (networkBitsPerSecond, networkCapacityBitsPerSecond) = Network();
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
        ThreadPool.GetMaxThreads(out var threadPoolMaxThreads, out _);
        using var process = Process.GetCurrentProcess();
        var startedAt = process.StartTime.ToUniversalTime();
        var catalogAvailable = await catalogTask;
        var tenantAvailable = await tenantTask;
        return new
        {
            cpuPercent, memoryTotalBytes, memoryAvailableBytes, networkBitsPerSecond, networkCapacityBitsPerSecond,
            diskName, diskTotalBytes, diskFreeBytes,
            processMemoryBytes = process.WorkingSet64,
            managedHeapBytes = GC.GetTotalMemory(false),
            processThreadCount = process.Threads.Count,
            threadPoolThreadCount = ThreadPool.ThreadCount,
            threadPoolMaxThreads,
            pendingWorkItems = ThreadPool.PendingWorkItemCount,
            processorCount = Environment.ProcessorCount,
            uptimeSeconds = (long)(DateTime.UtcNow - startedAt).TotalSeconds,
            startedAt, sampledAt = DateTime.UtcNow,
            catalogAvailable, tenantAvailable,
            status = catalogAvailable && tenantAvailable ? "running" : "degraded"
        };
    }

    private static (long? Total, long? Available) Memory()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
                return GlobalMemoryStatusEx(ref status) ? ((long)status.TotalPhysical, (long)status.AvailablePhysical) : (null, null);
            }
            if (OperatingSystem.IsLinux())
            {
                var values = File.ReadLines("/proc/meminfo").Where(line => line.StartsWith("MemTotal:") || line.StartsWith("MemAvailable:"))
                    .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    .ToDictionary(parts => parts[0], parts => long.Parse(parts[1], CultureInfo.InvariantCulture) * 1024);
                if (values.TryGetValue("MemTotal:", out var total) && values.TryGetValue("MemAvailable:", out var available)) return (total, available);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException or OverflowException) { }
        return (null, null);
    }

    /// <summary>读取网卡速率和链路容量，不访问数据库。</summary>
    public object NetworkSnapshot()
    {
        var (networkBitsPerSecond, networkCapacityBitsPerSecond) = Network();
        return new { networkBitsPerSecond, networkCapacityBitsPerSecond };
    }

    // 网卡收发速率和链路容量不等同于公网带宽配额。
    private static (double? Rate, long? Capacity) Network()
    {
        lock (NetworkGate)
        {
            try
            {
                var interfaces = NetworkInterface.GetAllNetworkInterfaces().Where(item => item.OperationalStatus == OperationalStatus.Up
                    && item.NetworkInterfaceType != NetworkInterfaceType.Loopback && item.NetworkInterfaceType != NetworkInterfaceType.Tunnel).ToArray();
                if (interfaces.Length == 0) return (null, null);
                var speeds = interfaces.Select(item => item.Speed).ToArray();
                long? capacity = speeds.All(speed => speed > 0) ? speeds.Sum() : null;
                if (previousNetwork != null && Stopwatch.GetElapsedTime(previousNetworkRead).TotalSeconds < 1)
                    return (lastNetworkRate, capacity);
                var current = interfaces.ToDictionary(item => item.Id, item => { var stats = item.GetIPv4Statistics(); return (Received: stats.BytesReceived, Sent: stats.BytesSent); });
                var now = Stopwatch.GetTimestamp();
                double? rate = null;
                if (previousNetwork != null && current.Keys.ToHashSet().SetEquals(previousNetwork.Keys))
                {
                    var elapsed = Stopwatch.GetElapsedTime(previousNetworkRead, now).TotalSeconds;
                    if (elapsed > 0 && current.All(item => item.Value.Received >= previousNetwork[item.Key].Received && item.Value.Sent >= previousNetwork[item.Key].Sent))
                        rate = current.Sum(item => (double)(item.Value.Received - previousNetwork[item.Key].Received) + item.Value.Sent - previousNetwork[item.Key].Sent) * 8 / elapsed;
                }
                previousNetwork = current;
                previousNetworkRead = now;
                lastNetworkRate = rate;
                return (rate, capacity);
            }
            catch (Exception error) when (error is NetworkInformationException or IOException or OverflowException or PlatformNotSupportedException) { return (null, null); }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    /// <summary>
    /// 使用独立短连接检查数据库 不影响当前请求事务
    /// </summary>
    /// <param name="database">服务端确定的数据库</param>
    /// <returns>是否可访问</returns>
    private async Task<bool> DatabaseAvailableAsync(string database)
    {
        var timeout = configuration.GetValue<int>("Monitoring:DatabaseTimeoutSeconds");
        try
        {
            using var db = factory.Create(database, timeoutSeconds: timeout);
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(timeout));
            if (database == factory.CatalogName) await db.Queryable<Organization>().Take(1).AnyAsync(cancellation.Token);
            else await db.Queryable<Menu>().Take(1).AnyAsync(cancellation.Token);
            return true;
        }
        catch (Exception error) when (error is NpgsqlException or OperationCanceledException or TimeoutException) { return false; }
    }

    /// <summary>
    /// 复用上次累计值计算区间 CPU 占用 不在请求中等待采样
    /// </summary>
    /// <returns>主机 CPU 百分比 不支持或读取失败返回空值</returns>
    private double? CpuPercent()
    {
        lock (CpuGate)
        {
            try
            {
                if (previousCpu is not null && Stopwatch.GetElapsedTime(previousCpuRead).TotalMilliseconds
                    < configuration.GetValue<int>("Monitoring:CpuSampleMilliseconds")) return lastCpuPercent;
                var current = CpuTimes();
                if (current is null) return null;
                if (previousCpu is { } before && current.Value.Total > before.Total && current.Value.Idle >= before.Idle)
                    lastCpuPercent = Math.Round(Math.Clamp(100d * (1d - (double)(current.Value.Idle - before.Idle)
                        / (current.Value.Total - before.Total)), 0, 100), 1);
                previousCpu = current;
                previousCpuRead = Stopwatch.GetTimestamp();
                return lastCpuPercent;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException or OverflowException) { return null; }
        }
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
