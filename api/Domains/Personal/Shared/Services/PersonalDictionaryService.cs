using API.Authentication.Services;
using API.Common.Repositories;
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Repositories;
using API.Tools.Common;
namespace API.Domains.Personal.Services;

public sealed class PersonalDictionaryService(CurrentUser current, PersonalDictionaryRepository repository, DatabaseUnitOfWork unit, AccountingMigrationRepository migration)
{
    public static async Task RequireOptionsAsync(CurrentUser actor,string type)
    {
        string[] codes=type.StartsWith("couple_",StringComparison.Ordinal)?["couple:read"]
            :type=="personal_note_operation"?["note-history:read","notes:read"]
            :["accounting:read","accounting-overview:read","accounting-accounts:read","accounting-categories:read","accounting-templates:read","accounting-currencies:read"];
        foreach(var code in codes)if(await actor.CanAsync(code))return;
        throw new BusinessException("没有该操作的权限",HttpStatusCode.Forbidden);
    }
    public Task<bool> SaveAsync(string type, PersonalDictionaryInput input) => unit.ExecuteAsync(async () =>
    {
        await migration.EnsureReadyAsync();
        if (input.Action is not ("create" or "update") || type is not ("note_label" or "couple_mood" or "couple_anniversary_category" or "couple_wish_category" or "couple_event_category" or "couple_checklist_category")
            || string.IsNullOrWhiteSpace(input.Code) || input.Code.Length > 100 || input.Code.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not ('_' or '-'))
            || string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 100) throw new BusinessException("字典类型或编码无效");
        if (type == "note_label")
        {
            if (input.SpaceId != null) throw new BusinessException("没有该操作的权限", HttpStatusCode.Forbidden);
            await current.RequireAsync("notes:" + input.Action);
        }
        else
        {
            await current.RequireAsync("couple:update");
            if (input.SpaceId == null || !await repository.CanMaintainSpaceAsync(input.SpaceId.Value, current.Id)) throw new BusinessException("没有该操作的权限", HttpStatusCode.Forbidden);
        }
        await repository.SaveAsync(type, input, current.Id);
        return true;
    }, "personal:dictionary", catalog: true);
}
