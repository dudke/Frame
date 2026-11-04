using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Personal.Entities;
/// <summary>平台库共享账本 保留创建人与共享关系审计</summary>
[SugarTable("personal_accounting_space")]
public sealed class AccountingLedgerSpace : BaseEntity
{
    /// <summary>记账账户标识。</summary>
    public long AccountId { get; set; }
    /// <summary>所有者用户标识。</summary>
    public long OwnerUserId { get; set; }
    /// <summary>结束时间。</summary>
    [SugarColumn(IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? EndedAt { get; set; }
}
