// 页面路由 /personal/accounting/entries
using API.Common.Entities;
using SqlSugar;

namespace API.Domains.Personal.Entities;

/// <summary>
/// 流水私有照片及文件 不向客户端暴露存储键
/// </summary>
[SugarTable("personal_accounting_attachment", TableDescription = "记账私有附件")]
[SugarIndex("ix_accounting_attachment_entry", nameof(EntryId), OrderByType.Asc)]
public sealed class AccountingAttachment : BaseEntity
{
    /// <summary>
    /// 所属流水
    /// </summary>
    public long EntryId { get; set; }
    /// <summary>
    /// 原始文件名
    /// </summary>
    [SugarColumn(Length = 260)] public string FileName { get; set; } = "";
    /// <summary>
    /// 服务端私有存储键
    /// </summary>
    [SugarColumn(Length = 500)] public string StorageKey { get; set; } = "";
    /// <summary>
    /// 实际字节数
    /// </summary>
    public long Length { get; set; }
}
