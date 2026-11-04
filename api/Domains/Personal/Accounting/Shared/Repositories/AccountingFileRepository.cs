using API.Infrastructure;
using API.Tools.Common;
using System.Text.RegularExpressions;
namespace API.Domains.Personal.Repositories;
/// <summary>记账附件随平台记录授权 不以当前组织作为文件边界 调用方必须先校验附件所属流水</summary>
public sealed class AccountingFileRepository(IWebHostEnvironment environment, IConfiguration configuration, FrameworkOptions limits)
{
    private string Root => Path.GetFullPath(configuration["Infrastructure:Storage:LocalRoot"] ?? "storage", environment.ContentRootPath);
    private string Resolve(string key)
    {
        if (!Regex.IsMatch(key, @"^(personal/accounting|[1-9][0-9]*(/[0-9]{4}/[0-9]{2}/[0-9]{2}/(图片|视频|excel|pdf|word|其他文件))?)/[a-f0-9]{32}(\.[a-z0-9]{1,10})?$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100))) throw new BusinessException("文件标识无效");
        var path = Root;
        if (Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new BusinessException("不支持链接目录");
        foreach (var part in key.Split('/'))
        {
            path = Path.Combine(path, part);
            if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new BusinessException("不支持链接目录");
        }
        return path;
    }
    /// <summary>记账附件：保存数据。</summary>
    /// <param name="input">请求数据。</param>
    /// <param name="name">名称。</param>
    /// <param name="token">取消令牌。</param>
    /// <returns>操作结果。</returns>
    public async Task<StoredFile> SaveAsync(Stream input, string name, CancellationToken token)
    {
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (!Regex.IsMatch(extension, @"^\.[a-z0-9]{1,10}$")) extension = "";
        var key = "personal/accounting/" + Guid.NewGuid().ToString("N") + extension;
        var path = Resolve(key); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var created = false;
        try { await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true); created = true; return new StoredFile(key, await StorageCopy.CopyAsync(input, output, limits.MaxUploadBytes, token)); }
        catch { if (created) File.Delete(path); throw; }
    }
    /// <summary>记账附件：打开附件读取流。</summary>
    /// <param name="key">存储键。</param>
    /// <param name="token">取消令牌。</param>
    /// <returns>操作结果。</returns>
    public Task<Stream> OpenReadAsync(string key, CancellationToken token = default) { token.ThrowIfCancellationRequested(); return Task.FromResult<Stream>(new FileStream(Resolve(key), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true)); }
    /// <summary>记账附件：删除记录。</summary>
    /// <param name="key">存储键。</param>
    /// <param name="token">取消令牌。</param>
    public Task DeleteAsync(string key, CancellationToken token) { token.ThrowIfCancellationRequested(); File.Delete(Resolve(key)); return Task.CompletedTask; }
}
