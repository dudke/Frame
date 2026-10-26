using API.Domains.Configuration.Entities;
using API.Domains.Logs.Entities;
using API.Tools.Common;
namespace API.Domains.Configuration.Services;

public sealed partial class SystemInfrastructureService
{
    private Task DeletePlatformDictionaryAsync(string type,string? code) => unit.ExecuteAsync(async()=>
    {
        await current.RequireAsync("organizations:update");
        await repository.DeletePlatformAsync(Code(type),code,current.Id);
        await PlatformDictionaryAuditAsync("dictionary:delete",type+":"+code);
        return true;
    },"platform:dictionary",catalog:true);
    private Task SavePlatformDefinitionAsync(string code, string name, string remark, bool enabled, string category) => unit.ExecuteAsync(async () =>
    {
        await current.RequireAsync("organizations:update");
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || remark.Length > 1000 || string.IsNullOrWhiteSpace(category) || category.Length > 100) throw new BusinessException("类型名称或说明长度无效");
        await repository.SavePlatformDefinitionAsync(new DictionaryType { Code = Code(code), Name = name, Remark = remark, Category = category, Enabled = enabled, CreatedByUserId = current.Id });
        await PlatformDictionaryAuditAsync("dictionary:definition", code);
        return true;
    }, "platform:dictionary", catalog: true);
    private Task SavePlatformItemAsync(string type, string code, string name, int sort, bool enabled, string remark) => unit.ExecuteAsync(async () =>
    {
        await current.RequireAsync("organizations:update");
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || remark.Length > 1000 || string.IsNullOrEmpty(code) || code.Length > 100) throw new BusinessException("字典名称长度必须为 1 至 100");
        var definitions = await repository.PlatformDefinitionsAsync();
        if (!definitions.Any(x => x.Code == type)) throw new BusinessException("字典类型不存在");
        var item = (await repository.PlatformItemsAsync(type, true)).FirstOrDefault(x => x.Code == code);
        await repository.SavePlatformItemAsync(new DictionaryItem { Type = Code(type), Code = item?.IsSystem == true ? code : Code(code), Name = name, Sort = sort, Enabled = enabled, Remark = remark, CreatedByUserId = current.Id });
        await PlatformDictionaryAuditAsync("dictionary:save", type + ":" + code);
        return true;
    }, "platform:dictionary", catalog: true);
    private Task PlatformDictionaryAuditAsync(string action, string target) => repository.InsertPlatformAuditAsync(new BusinessAuditLog
        { Action = action, Module = "dictionary", Target = target, CreatedByUserId = current.Id, UserName = http.HttpContext?.User.Identity?.Name ?? "", TraceId = http.HttpContext?.TraceIdentifier ?? "" });
}
