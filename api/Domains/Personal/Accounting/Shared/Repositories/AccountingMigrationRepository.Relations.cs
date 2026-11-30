using API.Common.Entities;
using API.Domains.Personal.Couple.Entities;
using API.Domains.SystemManagement.Entities;
using API.Tools.Common;
using API.Domains.Personal.Entities;
using System.Text.Json;
using SqlSugar;
namespace API.Domains.Personal.Repositories;

public sealed partial class AccountingMigrationRepository
{
    private static async Task CheckSharedRelations(SqlSugarClient db)
    {
        if (await db.Queryable<CoupleRelationship>().Where(x => x.FirstUserId == x.SecondUserId
            || !SqlFunc.Subqueryable<User>().Where(u => u.Id == x.FirstUserId).Any() || !SqlFunc.Subqueryable<User>().Where(u => u.Id == x.SecondUserId).Any()).AnyAsync()
            || await db.Queryable<CoupleRecord>().Where(x => x.CoupleId != 0 && !SqlFunc.Subqueryable<CoupleRelationship>().Where(p => p.Id == x.CoupleId && (p.FirstUserId == x.CreatedByUserId || p.SecondUserId == x.CreatedByUserId)).Any()).AnyAsync()
            || await db.Queryable<CoupleInteraction>().Where(x => !SqlFunc.Subqueryable<CoupleRecord>().Where(r => r.Id == x.RecordId && (r.CreatedByUserId == x.CreatedByUserId
                || SqlFunc.Subqueryable<CoupleRelationship>().Where(p => p.Id == r.CoupleId && (p.FirstUserId == x.CreatedByUserId || p.SecondUserId == x.CreatedByUserId)).Any())).Any()).AnyAsync()
            || await db.Queryable<CoupleFile>().Where(x => !SqlFunc.Subqueryable<CoupleRecord>().Where(r => r.Id == x.RecordId && r.CreatedByUserId == x.CreatedByUserId).Any()).AnyAsync()
            || await db.Queryable<CoupleDelivery>().Where(x => !SqlFunc.Subqueryable<CoupleRecord>().Where(r => r.Id == x.RecordId && (r.CreatedByUserId == x.UserId
                || SqlFunc.Subqueryable<CoupleRelationship>().Where(p => p.Id == r.CoupleId && (p.FirstUserId == x.UserId || p.SecondUserId == x.UserId)).Any())).Any()).AnyAsync())
            throw new BusinessException("共享历史关联或参与者归属不一致，请人工核对", HttpStatusCode.Conflict);
        foreach (var type in MigratedTypes.Where(x => x.IsSubclassOf(typeof(CoupleContent)) || x.IsSubclassOf(typeof(CoupleInteractionContent))))
            await (Task)typeof(AccountingMigrationRepository).GetMethod(nameof(CheckContentParent),System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)!
                .MakeGenericMethod(type).Invoke(null,[db,type.IsSubclassOf(typeof(CoupleInteractionContent))])!;
    }
    private static async Task CheckContentParent<T>(SqlSugarClient db, bool interaction) where T : BaseEntity,new()
    {
        var kind=typeof(T).Name["Couple".Length..^"Content".Length].ToLowerInvariant();
        var invalid = interaction
            ? await db.Queryable<T>().Where(x => !SqlFunc.Subqueryable<CoupleInteraction>().Where(p => p.Id == x.Id && p.Kind == kind && p.CreatedByUserId == x.CreatedByUserId && (p.OrganizationId == x.OrganizationId || p.OrganizationId == null && x.OrganizationId == null)).Any()).AnyAsync()
            : await db.Queryable<T>().Where(x => !SqlFunc.Subqueryable<CoupleRecord>().Where(p => p.Id == x.Id && p.Kind == kind && p.CreatedByUserId == x.CreatedByUserId && (p.OrganizationId == x.OrganizationId || p.OrganizationId == null && x.OrganizationId == null)).Any()).AnyAsync();
        if (invalid) throw new BusinessException("共享历史关联或参与者归属不一致，请人工核对", HttpStatusCode.Conflict);
    }
    private static async Task CheckTemplateRelations(SqlSugarClient db)
    {
        foreach(var template in await db.Queryable<AccountingTemplate>().ToListAsync())
        {
            using var document=JsonDocument.Parse(template.Payload);
            foreach(var reference in TemplateReferences(document.RootElement))
            {
                var valid=reference.Kind=="account"
                    ? await db.Queryable<PersonalAccount>().Where(x=>x.Id==reference.Id&&(x.CreatedByUserId==template.CreatedByUserId || x.SharedSpaceId!=null&&SqlFunc.Subqueryable<AccountingLedgerMember>().Where(m=>m.SpaceId==x.SharedSpaceId&&m.UserId==template.CreatedByUserId&&!m.IsDeleted).Any())).AnyAsync()
                    : await db.Queryable<AccountingCategory>().Where(x => x.Id == reference.Id
                        && (x.CreatedByUserId == template.CreatedByUserId || SqlFunc.Subqueryable<AccountingLedgerSpace>()
                            .Where(s => (s.Id == x.SharedSpaceId || s.OwnerUserId == x.CreatedByUserId
                                || SqlFunc.Subqueryable<AccountingEntry>().Where(e => e.SharedSpaceId == s.Id && e.CategoryId == x.Id).Any())
                                && SqlFunc.Subqueryable<AccountingLedgerMember>().Where(m => m.SpaceId == s.Id && m.UserId == template.CreatedByUserId).Any()).Any())).AnyAsync();
                if(!valid)throw new BusinessException("历史数据关联不完整或账号归属冲突，请核对后迁移",HttpStatusCode.Conflict);
            }
        }
    }
    private static long[] TemplateIds(string payload,string kind)
    {
        using var document=JsonDocument.Parse(payload);
        return TemplateReferences(document.RootElement).Where(x=>x.Kind==kind).Select(x=>x.Id).ToArray();
    }
    private static IEnumerable<(string Kind,long Id)> TemplateReferences(JsonElement node)
        {
            if(node.ValueKind==JsonValueKind.Array){foreach(var item in node.EnumerateArray())foreach(var reference in TemplateReferences(item))yield return reference;}
            if(node.ValueKind!=JsonValueKind.Object)yield break;
            foreach(var property in node.EnumerateObject())
            {
                var key=property.Name.ToLowerInvariant();
                if(key is "accountid" or "toaccountid" or "categoryid")
                {
                    var text=property.Value.ValueKind==JsonValueKind.String?property.Value.GetString():property.Value.ToString();
                    if(long.TryParse(text,out var id)&&id>0)yield return(key=="categoryid"?"category":"account",id);
                }
                else foreach(var reference in TemplateReferences(property.Value))yield return reference;
            }
        }
}
