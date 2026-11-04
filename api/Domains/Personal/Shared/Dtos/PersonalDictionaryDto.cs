namespace API.Domains.Personal.Dtos;
/// <summary>个人字典项保存请求</summary>
/// <param name="Code">业务编码。</param>
/// <param name="Name">名称。</param>
/// <param name="Enabled">是否启用。</param>
/// <param name="Sort">排序值。</param>
/// <param name="SpaceId">共享空间标识。</param>
/// <param name="Action">操作类型。</param>
public sealed record PersonalDictionaryInput(string Code, string Name, bool Enabled, int Sort, long? SpaceId, string Action);
