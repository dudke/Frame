using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Personal.Entities;
/// <summary>平台库共享账本，保留创建人与共享关系审计。</summary>
[SugarTable("personal_accounting_space")]
public sealed class AccountingLedgerSpace : BaseEntity
{
    public long AccountId { get; set; }
    public long OwnerUserId { get; set; }
    [SugarColumn(IsNullable = true, ColumnDataType = "timestamp with time zone")] public DateTime? EndedAt { get; set; }
}
