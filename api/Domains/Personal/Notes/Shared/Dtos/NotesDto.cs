// 页面路由 /personal/notes/entries
// 页面路由 /personal/notes/history
// 页面路由 /personal/notes/notebooks
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Personal.Dtos;

public sealed record NotePinInput([Required] bool? IsPinned, [Required] DateTime? Version);

/// <summary>保存便签及附件的单次提交，审计与归属由服务端确定。</summary>
public sealed class NoteInput
{
    /// <summary>
    /// 所属便签本 零表示默认便签本
    /// </summary>
    [Range(0, long.MaxValue)] public long NotebookId { get; set; }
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
    /// 所属便签本 空值查询全部 零查询默认便签本
    /// </summary>
    [Range(0, long.MaxValue)] public long? NotebookId { get; set; }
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
    /// 全文关键词匹配方式 与公共查询组件保持一致
    /// </summary>
    [RegularExpression("^(contains|eq|notContains|in)$")] public string KeywordOperator { get; set; } = "contains";
    /// <summary>
    /// 全文多选查询的准确匹配值
    /// </summary>
    public string[] Keywords { get; set; } = [];
    /// <summary>
    /// 其他公开字段的公共查询条件
    /// </summary>
    public string? Filters { get; set; }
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
/// 新建及重命名便签本的输入
/// </summary>
public sealed class NotebookInput
{
    /// <summary>
    /// 便签本名称
    /// </summary>
    [Required, StringLength(80)] public string Name { get; set; } = "";
    [RegularExpression("^(book|work|home|star|archive)$")] public string? Icon { get; set; }
    /// <summary>
    /// 修改前的版本
    /// </summary>
    public DateTime? Version { get; set; }
}

/// <summary>
/// 移动便签的归属及并发版本
/// </summary>
public sealed class NoteMoveInput
{
    /// <summary>
    /// 目标便签本 零表示默认便签本
    /// </summary>
    [Range(0, long.MaxValue)] public long NotebookId { get; set; }
    /// <summary>
    /// 修改前的版本
    /// </summary>
    public DateTime Version { get; set; }
}

/// <summary>
/// 本人历史快照查询 便签本名称保留当时值以查询已删除便签本
/// </summary>
public sealed class NoteHistoryQuery
{
    /// <summary>
    /// 页码
    /// </summary>
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    /// <summary>
    /// 每页数量
    /// </summary>
    [Range(1, int.MaxValue)] public int PageSize { get; set; } = 20;
    /// <summary>
    /// 指定便签的历史
    /// </summary>
    [Range(1, long.MaxValue)] public long? NoteId { get; set; }
    [Range(0, long.MaxValue)] public long? NotebookId { get; set; }
    [StringLength(200)] public string? Keyword { get; set; }
    public DateTime? From { get; set; }
    public DateTime? Until { get; set; }
    /// <summary>
    /// 通用字段查询 JSON 只接受历史公开白名单
    /// </summary>
    public string? Filters { get; set; }

}

/// <summary>
/// 便签工作簿的业务内容 附件与正文按所属便签归集
/// </summary>
/// <param name="Title">标题</param>
/// <param name="Content">完整 Markdown</param>
/// <param name="Tags">标签</param>
/// <param name="IsPinned">置顶</param>
/// <param name="Attachments">附件</param>
public sealed record NoteTransferItem(string Title, string Content, string[] Tags, bool IsPinned, List<NoteTransferFile> Attachments);

/// <summary>
/// 私有附件的可移植副本 不包含存储路径
/// </summary>
/// <param name="FileName">原始名称</param>
/// <param name="Data">原始字节</param>
public sealed record NoteTransferFile(string FileName, byte[] Data);

/// <summary>
/// 工作簿字段白名单 实体字段优先读取实体说明 附表字段使用显示元数据
/// </summary>
public sealed class NoteWorkbookRow
{
    /// <summary>
    /// 序号
    /// </summary>
    [System.ComponentModel.DisplayName("序号")] public string Index { get; set; } = "";
    /// <summary>
    /// 标题
    /// </summary>
    [System.ComponentModel.DisplayName("标题")] public string Title { get; set; } = "";
    /// <summary>
    /// 正文
    /// </summary>
    [System.ComponentModel.DisplayName("正文")] public string Content { get; set; } = "";
    /// <summary>
    /// 标签
    /// </summary>
    [System.ComponentModel.DisplayName("标签")] public string Tags { get; set; } = "";
    /// <summary>
    /// 置顶
    /// </summary>
    [System.ComponentModel.DisplayName("置顶")] public string IsPinned { get; set; } = "";
    /// <summary>
    /// 附件说明
    /// </summary>
    [System.ComponentModel.DisplayName("附件说明")] public string AttachmentNames { get; set; } = "";
    /// <summary>
    /// 便签序号
    /// </summary>
    [System.ComponentModel.DisplayName("便签序号")] public string NoteIndex { get; set; } = "";
    /// <summary>
    /// 分段序号
    /// </summary>
    [System.ComponentModel.DisplayName("分段序号")] public string Part { get; set; } = "";
    /// <summary>
    /// 附件序号
    /// </summary>
    [System.ComponentModel.DisplayName("附件序号")] public string FileIndex { get; set; } = "";
    /// <summary>
    /// 文件名
    /// </summary>
    [System.ComponentModel.DisplayName("文件名")] public string FileName { get; set; } = "";
    /// <summary>
    /// 总段数
    /// </summary>
    [System.ComponentModel.DisplayName("总段数")] public string PartCount { get; set; } = "";
    /// <summary>
    /// 内容
    /// </summary>
    [System.ComponentModel.DisplayName("内容")] public string Data { get; set; } = "";
}
