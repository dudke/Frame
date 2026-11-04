// 页面路由 /configuration/service-files
using API.Common.Services;
using API.Domains.Configuration.ServiceFiles.Dtos;
using API.Tools.Common;

namespace API.Domains.Configuration.ServiceFiles.Repositories;

/// <summary>
/// 只访问当前授权组织的本地 storage 文件 拒绝穿越及符号链接
/// </summary>
/// <param name="environment">应用内容根目录</param>
/// <param name="configuration">存储部署配置</param>
/// <param name="organization">授权组织上下文</param>
/// <param name="connections">数据库连接集合。</param>
/// <param name="factory">数据库连接工厂。</param>
public sealed class ServiceFilesRepository(IWebHostEnvironment environment, IConfiguration configuration, OrganizationContext organization, API.Infrastructure.DatabaseConnections connections, API.Infrastructure.DatabaseFactory factory)
{
    private HashSet<string>? personalKeys;
    private HashSet<string> PersonalKeys()
    {
        if (personalKeys != null) return personalKeys;
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Read(SqlSugar.SqlSugarClient db)
        {
            if (db.DbMaintenance.IsAnyTable("personal_note_attachment", false)) keys.UnionWith(db.Queryable<API.Domains.Personal.Entities.NoteAttachment>().Select(x => x.StorageKey).ToList());
            if (db.DbMaintenance.IsAnyTable("personal_accounting_attachment", false)) keys.UnionWith(db.Queryable<API.Domains.Personal.Entities.AccountingAttachment>().Select(x => x.StorageKey).ToList());
            if (db.DbMaintenance.IsAnyTable("personal_couple_file", false)) keys.UnionWith(db.Queryable<API.Domains.Personal.Couple.Entities.CoupleFile>().Select(x => x.StorageKey).ToList());
        }
        Read(connections.Catalog);
        // 未迁移和已软删除记录的旧文件也不能被组织目录权限读取
        var organizations = connections.Catalog.Queryable<API.Domains.Platform.Entities.Organization>().Where(x => x.IsReady).ToList();
        foreach (var org in organizations.Where(x => organization.IsAdministrator || x.Id == organization.Id))
        { using var db = factory.Create(org.DatabaseName); Read(db); }
        return personalKeys = keys;
    }
    private bool IsPersonal(string path)
    {
        var storage = System.IO.Path.GetFullPath(configuration["Infrastructure:Storage:LocalRoot"] ?? "storage", environment.ContentRootPath);
        var key = System.IO.Path.GetRelativePath(storage, path).Replace('\\', '/');
        return key.Equals("personal", StringComparison.OrdinalIgnoreCase) || key.StartsWith("personal/", StringComparison.OrdinalIgnoreCase) || PersonalKeys().Contains(key);
    }
    /// <summary>
    /// 当前组织的存储根目录
    /// </summary>
    private string Root => System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.Combine(System.IO.Path.GetFullPath(configuration["Infrastructure:Storage:LocalRoot"] ?? "storage", environment.ContentRootPath), organization.IsAdministrator ? "" : organization.RequiredId.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>
    /// 校验组织目录边界并逐级拒绝重解析点
    /// </summary>
    /// <param name="relative">组织根内相对路径</param>
    /// <returns>经验证的本地路径</returns>
    public string Resolve(string relative)
    {
        if (relative.Length > 1000 || relative.Contains('\\') || relative.Contains(':') || relative.StartsWith('/')
            || relative.Split('/').Any(part => part is "." or ".." || part.EndsWith('.') || part.EndsWith(' ') || part.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)) throw new BusinessException("文件路径无效");
        var root = Root;
        var target = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, relative));
        if (IsPersonal(target)) throw new BusinessException("没有该操作的权限", HttpStatusCode.Forbidden);
        if (target != root && !target.StartsWith(root + System.IO.Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new BusinessException("文件路径无效");
        var storage = System.IO.Path.GetFullPath(configuration["Infrastructure:Storage:LocalRoot"] ?? "storage", environment.ContentRootPath);
        if (Directory.Exists(storage) && (File.GetAttributes(storage) & FileAttributes.ReparsePoint) != 0) throw new BusinessException("不支持链接目录");
        var current = root;
        foreach (var part in new[] { "" }.Concat(relative.Split('/', StringSplitOptions.RemoveEmptyEntries)))
        {
            current = System.IO.Path.Combine(current, part);
            if ((Directory.Exists(current) || File.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new BusinessException("不支持链接目录");
        }
        return target;
    }

    /// <summary>
    /// 遍历文件和目录 跳过符号链接 不忽略读取错误
    /// </summary>
    /// <param name="directory">已验证目录</param>
    /// <param name="token">取消令牌</param>
    /// <returns>真实文件枚举</returns>
    public IEnumerable<FileInfo> Files(string directory, CancellationToken token)
    {
        foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos())
        {
            token.ThrowIfCancellationRequested();
            if (IsPersonal(entry.FullName)) continue;
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) continue;
            if (entry is DirectoryInfo child) { foreach (var file in Files(child.FullName, token)) yield return file; }
            else if (entry is FileInfo file) yield return file;
        }
    }

    /// <summary>
    /// 读取当前层级条目并计算各目录实际文件空间
    /// </summary>
    /// <param name="relative">组织根内路径</param>
    /// <param name="token">取消令牌</param>
    /// <returns>当前层级文件和目录</returns>
    public List<ServiceFileEntry> List(string relative, CancellationToken token)
    {
        var directory = Resolve(relative);
        if (!Directory.Exists(directory)) return relative.Length == 0 ? [] : throw new BusinessException("目录不存在");
        return new DirectoryInfo(directory).EnumerateFileSystemInfos().Where(entry => (entry.Attributes & FileAttributes.ReparsePoint) == 0 && !IsPersonal(entry.FullName))
            .Select(entry => {
                token.ThrowIfCancellationRequested();
                var folder = entry is DirectoryInfo;
                var size = folder ? Files(entry.FullName, token).Sum(file => file.Length) : ((FileInfo)entry).Length;
                var key = relative.Length == 0 ? entry.Name : relative.TrimEnd('/') + "/" + entry.Name;
                return new ServiceFileEntry(entry.Name, key, folder, folder ? "目录" : entry.Extension.TrimStart('.').ToUpperInvariant(), size);
            }).OrderByDescending(entry => entry.IsDirectory).ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
