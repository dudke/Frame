// 页面路由 /configuration/service-files
using API.Domains.Configuration.ServiceFiles.Dtos;
using API.Domains.Configuration.ServiceFiles.Repositories;
using API.Tools.Common;
using System.IO.Compression;

namespace API.Domains.Configuration.ServiceFiles.Services;

/// <summary>
/// 文件浏览和下载业务 目录下载生成临时 ZIP 并随响应关闭清理
/// </summary>
/// <param name="repository">组织本地存储访问</param>
public sealed class ServiceFilesService(ServiceFilesRepository repository)
{
    /// <summary>
    /// 读取目录层级及空间占用
    /// </summary>
    /// <param name="path">组织根内路径</param>
    /// <param name="token">取消令牌</param>
    /// <returns>目录和文件信息</returns>
    public List<ServiceFileEntry> List(string path, CancellationToken token) => repository.List(path, token);

    /// <summary>
    /// 下载单个文件或将当前层级打包为 ZIP 不加载完整文件到内存
    /// </summary>
    /// <param name="path">组织根内路径</param>
    /// <param name="token">取消令牌</param>
    /// <returns>响应流及下载名称</returns>
    public async Task<(Stream Content, string Name)> DownloadAsync(string path, CancellationToken token)
    {
        var target = repository.Resolve(path);
        if (File.Exists(target)) return (new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true), System.IO.Path.GetFileName(target));
        if (!Directory.Exists(target)) throw new BusinessException("目录不存在");
        var temporary = new FileStream(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".zip"),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        try
        {
            using (var zip = new ZipArchive(temporary, ZipArchiveMode.Create, true))
            {
                foreach (var file in repository.Files(target, token))
                {
                    // 打开前再次校验路径 避免遍历期间被替换为链接
                    var key = path.Length == 0 ? System.IO.Path.GetRelativePath(target, file.FullName).Replace('\\', '/') : path.TrimEnd('/') + "/" + System.IO.Path.GetRelativePath(target, file.FullName).Replace('\\', '/');
                    var safePath = repository.Resolve(key);
                    var entry = zip.CreateEntry(System.IO.Path.GetRelativePath(target, safePath).Replace('\\', '/'), CompressionLevel.Fastest);
                    await using var input = new FileStream(safePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
                    await using var output = entry.Open();
                    await input.CopyToAsync(output, token);
                }
            }
            temporary.Position = 0;
            return (temporary, (path.Length == 0 ? "storage" : System.IO.Path.GetFileName(target)) + ".zip");
        }
        catch { await temporary.DisposeAsync(); throw; }
    }
}
