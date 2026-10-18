using System.ComponentModel.DataAnnotations;

namespace API.Domains.Personal.Dtos;

/// <summary>
/// 保存便签及附件的单次提交 审计与归属由服务端确定
/// </summary>
public sealed class NoteInput
{
    /// <summary>
    /// 便签标题
    /// </summary>
    [StringLength(200)] public string? Title { get; set; } = "";
    /// <summary>
    /// JSON 字符串编码的 Markdown 正文 避免表单传输改变换行
    /// </summary>
    public string ContentJson { get; set; } = "\"\"";
    /// <summary>
    /// 便签标签
    /// </summary>
    [StringLength(1000)] public string? Tags { get; set; } = "";
    /// <summary>
    /// 是否置顶
    /// </summary>
    public bool IsPinned { get; set; }
    /// <summary>
    /// 原始修改版本
    /// </summary>
    public DateTime? Version { get; set; }
    /// <summary>
    /// 本次保留的已有附件标识
    /// </summary>
    public List<long> RetainedAttachmentIds { get; set; } = [];
    /// <summary>
    /// 本次新增附件
    /// </summary>
    public List<IFormFile> Files { get; set; } = [];
}

/// <summary>
/// 个人便签分页查询 日期范围由客户端按本地日期转为 UTC
/// </summary>
public sealed class NoteQuery
{
    /// <summary>
    /// 查询页码
    /// </summary>
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    /// <summary>
    /// 每页记录数
    /// </summary>
    [Range(1, 60)] public int PageSize { get; set; } = 12;
    /// <summary>
    /// 全文关键词
    /// </summary>
    [StringLength(200)] public string? Keyword { get; set; } = "";
    /// <summary>
    /// 单个标签
    /// </summary>
    [StringLength(100)] public string? Tag { get; set; } = "";
    /// <summary>
    /// 开始时间 UTC 包含端点
    /// </summary>
    public DateTime? From { get; set; }
    /// <summary>
    /// 结束时间 UTC 不包含端点
    /// </summary>
    public DateTime? Until { get; set; }
    /// <summary>
    /// 只查询置顶便签
    /// </summary>
    public bool PinnedOnly { get; set; }
    /// <summary>
    /// 只查询含附件便签
    /// </summary>
    public bool WithAttachments { get; set; }
    /// <summary>
    /// 是否按最早记录排序
    /// </summary>
    public bool OldestFirst { get; set; }
}

/// <summary>
/// 可往返的私人便签备份 不接受来源归属及审计字段
/// </summary>
/// <param name="Format">固定格式版本</param>
/// <param name="Notes">完整记录</param>
public sealed record NoteBackup(string Format, List<NoteBackupItem> Notes);

/// <summary>
/// 备份业务内容 附件内容以 Base64 编码
/// </summary>
/// <param name="Title">标题</param>
/// <param name="Content">完整 Markdown</param>
/// <param name="Tags">标签</param>
/// <param name="IsPinned">置顶</param>
/// <param name="Attachments">附件</param>
public sealed record NoteBackupItem(string Title, string Content, string[] Tags, bool IsPinned, List<NoteBackupFile> Attachments);

/// <summary>
/// 私有附件的可移植副本 不包含存储路径
/// </summary>
/// <param name="FileName">原始名称</param>
/// <param name="Data">原始字节</param>
public sealed record NoteBackupFile(string FileName, byte[] Data);
