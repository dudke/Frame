using API.Authentication.Services;
using API.Common.Repositories;
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Repositories;
namespace API.Domains.Personal.Services;

/// <summary>平台明确授权，不从组织角色、成员或部门推导个人数据读取范围。</summary>
public sealed class PersonalAuthorizationService(PersonalAuthorizationRepository repository, CurrentUser current, DatabaseUnitOfWork unit)
{
    public async Task<object> TargetsAsync(string name) { await current.RequireAsync("organizations:update"); return await repository.TargetsAsync(name); }
    public async Task<object> GetAsync(long user)
    {
        await current.RequireAsync("organizations:update");
        return await repository.AccessAsync(user);
    }
    public Task<bool> SaveReadAsync(PersonalAccessInput input) => unit.ExecuteAsync(async () =>
    {
        await current.RequireAsync("organizations:update");
        await repository.SaveReadAsync(input, current.Id);
        return true;
    }, "personal:authorization", catalog: true);
    public Task<bool> SaveRoleAsync(PersonalRoleInput input) => unit.ExecuteAsync(async () =>
    {
        await current.RequireAsync("organizations:update");
        await repository.SaveRoleAsync(input, current.Id);
        return true;
    }, "personal:authorization", catalog: true);
}
