using API.Common.Services;
using API.Domains.Platform.Entities;
using API.Tools.Common;
using System.Text.RegularExpressions;
using System.Buffers;
using System.Globalization;

namespace API.Infrastructure;

/// <summary>
/// 本地存储成功后的键与实际写入字节数
/// </summary>
/// <param name="Key">业务键或组织文件键</param>
/// <param name="Length">附件实际字节数</param>
public sealed record StoredFile(string Key, long Length);
/// <summary>
/// 文件存储契约 访问必须通过组织键校验
/// </summary>
public interface IFileStorage
{
    /// <summary>
    /// 保存上传流并返回组织文件键及实际大小
    /// </summary>
    /// <param name="content">文件流或消息正文</param>
    /// <param name="fileName">原始文件名 仅用于扩展名处理</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>组织文件键与实际写入字节数</returns>
    Task<StoredFile> SaveAsync(Stream content, string fileName, CancellationToken cancellationToken = default);
    /// <summary>
    /// 打开当前组织文件流 由调用方负责释放
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>只读文件流 由调用方释放</returns>
    Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default);
    /// <summary>
    /// 删除当前组织文件
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    Task DeleteAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>
/// 文件键只由服务器生成 下载和删除限制为同一组织
/// </summary>
/// <param name="organization">已验证的当前组织上下文</param>
public sealed class StorageKeys(OrganizationContext organization)
{
    /// <summary>
    /// 私有文件键白名单 限制组织日期类型和随机文件名
    /// </summary>
    private static readonly Regex KeyPattern = new(@"^(?<organization>[1-9][0-9]*)/(?:(?<date>[0-9]{4}/[0-9]{2}/[0-9]{2})/(图片|视频|excel|pdf|word|其他文件)/)?[a-f0-9]{32}(\.[a-z0-9]{1,10})?$",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    /// <summary>
    /// 创建带组织前缀的随机文件键 保留文件扩展名
    /// </summary>
    /// <param name="fileName">原始文件名 仅用于扩展名处理</param>
    /// <returns>处理后的字符串</returns>
    public string Create(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!Regex.IsMatch(extension, "^\\.[a-z0-9]{1,10}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100))) extension = "";
        var type = extension switch
        {
            ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" or ".bmp" or ".svg" or ".avif" or ".heic" or ".ico" => "图片",
            ".mp4" or ".webm" or ".mov" or ".mkv" or ".avi" or ".m4v" or ".wmv" or ".flv" or ".3gp" => "视频",
            ".xls" or ".xlsx" or ".csv" or ".tsv" or ".xlsm" => "excel",
            ".pdf" => "pdf",
            ".doc" or ".docx" or ".rtf" or ".odt" => "word",
            _ => "其他文件"
        };
        var date = DateTime.UtcNow.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
        return $"{organization.RequiredId}/{date}/{type}/{Guid.NewGuid():N}{extension}";
    }
    /// <summary>
    /// 验证文件键格式及所属组织 拒绝目录穿越与跨组织访问
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <returns>处理后的字符串</returns>
    public string Validate(string key)
    {
        var match = KeyPattern.Match(key ?? "");
        if (!match.Success || match.Groups["organization"].Value != organization.RequiredId.ToString(CultureInfo.InvariantCulture)
            || match.Groups["date"].Success && !DateOnly.TryParseExact(match.Groups["date"].Value, "yyyy/MM/dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new BusinessException("文件标识无效或不属于当前组织", HttpStatusCode.NotFound);
        return key!;
    }
}

/// <summary>
/// 每个请求最多复制配置大小 避免以虚假 Content Length 绕过限制
/// </summary>
public static class StorageCopy
{
    /// <summary>
    /// 按流复制并累计实际字节数 超过上传上限时立即终止
    /// </summary>
    /// <param name="input">经参数校验的业务输入</param>
    /// <param name="output">目标写入流</param>
    /// <param name="maxBytes">允许复制的最大字节数</param>
    /// <param name="token">取消令牌</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public static async Task<long> CopyAsync(Stream input, Stream output, long maxBytes, CancellationToken token)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(81920);
        long total = 0;
        try
        {
            int read;
            while ((read = await input.ReadAsync(buffer.AsMemory(0, 81920), token)) > 0)
            {
                total += read;
                if (total > maxBytes) throw new BusinessException("文件超过上传大小限制", HttpStatusCode.RequestEntityTooLarge);
                await output.WriteAsync(buffer.AsMemory(0, read), token);
            }
            return total;
        }
        finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
    }
}

/// <summary>
/// 本地私有存储 不通过静态文件中间件公开上传目录
/// </summary>
/// <param name="keys">组织文件键生成与校验服务</param>
/// <param name="environment">应用运行环境及内容根目录</param>
/// <param name="configuration">应用配置</param>
/// <param name="limits">框架容量及查询限制</param>
/// <param name="personalFiles">个人文件边界仓储。</param>
public sealed class LocalFileStorage(StorageKeys keys, IWebHostEnvironment environment, IConfiguration configuration, FrameworkOptions limits, API.Domains.Personal.Repositories.PersonalFileBoundaryRepository personalFiles) : IFileStorage
{
    /// <summary>
    /// 从部署配置解析的文件存储绝对根目录
    /// </summary>
    private string Root => Path.GetFullPath(configuration["Infrastructure:Storage:LocalRoot"] ?? "storage", environment.ContentRootPath);
    /// <summary>
    /// 校验组织文件键后解析本地绝对文件路径
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <returns>处理后的字符串</returns>
    private string Resolve(string key)
    {
        var safeKey = keys.Validate(key);
        if (personalFiles.Contains(safeKey)) throw new BusinessException("没有该操作的权限", HttpStatusCode.Forbidden);
        var path = Root;
        foreach (var part in new[] { "" }.Concat(safeKey.Split('/')))
        {
            path = Path.Combine(path,part);
            if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new BusinessException("不支持链接目录");
        }
        return path;
    }
    /// <summary>
    /// 写入组织本地目录 失败时清理未完成文件
    /// </summary>
    /// <param name="content">文件流或消息正文</param>
    /// <param name="fileName">原始文件名 仅用于扩展名处理</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>组织文件键与实际写入字节数</returns>
    public async Task<StoredFile> SaveAsync(Stream content, string fileName, CancellationToken cancellationToken = default)
    {
        var key = keys.Create(fileName);
        var path = Resolve(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var created = false;
        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
            created = true;
            var length = await StorageCopy.CopyAsync(content, output, limits.MaxUploadBytes, cancellationToken);
            return new StoredFile(key, length);
        }
        catch { if (created) File.Delete(path); throw; }
    }
    /// <summary>
    /// 校验组织文件键后打开只读流 由调用方释放
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>只读文件流 由调用方释放</returns>
    public Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = Resolve(key);
        if (!File.Exists(path)) throw new BusinessException("文件不存在", HttpStatusCode.NotFound);
        return Task.FromResult<Stream>(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true));
    }
    /// <summary>
    /// 校验文件归属后删除本地文件
    /// </summary>
    /// <param name="key">业务键或组织文件键</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        File.Delete(Resolve(key));
        return Task.CompletedTask;
    }
}
