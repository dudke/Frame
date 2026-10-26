// 页面路由 /configuration/service-files
namespace API.Domains.Configuration.ServiceFiles.Dtos;

/// <summary>
/// 目录或文件的相对位置及实际占用 不暴露服务器绝对路径
/// </summary>
/// <param name="Name">存储名称</param>
/// <param name="Path">组织根目录内的相对路径</param>
/// <param name="IsDirectory">是否为目录</param>
/// <param name="Type">文件扩展名或目录类型</param>
/// <param name="Size">实际字节数</param>
public sealed record ServiceFileEntry(string Name, string Path, bool IsDirectory, string Type, long Size);
