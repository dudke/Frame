using API.Common.Entities;
using SqlSugar;
namespace API.Domains.Personal.Entities;
[SugarTable("personal_accounting_member")]
[SugarIndex("ux_accounting_member", nameof(SpaceId), OrderByType.Asc, nameof(UserId), OrderByType.Asc, true)]
public sealed class AccountingLedgerMember : BaseEntity
{
    public long SpaceId { get; set; }
    public long UserId { get; set; }
    /// <summary>pending/active/rejected/revoked/ended；active 可读写，ended 仅保留历史读取。</summary>
    [SugarColumn(Length = 16)] public string Status { get; set; } = "pending";
}
